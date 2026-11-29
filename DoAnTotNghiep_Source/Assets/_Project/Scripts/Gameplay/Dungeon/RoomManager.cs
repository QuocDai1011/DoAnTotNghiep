using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>
    /// Theo dõi người chơi đang ở phòng nào (TDD mục 6 bước 5):
    /// - Báo cho phòng khi người chơi bước vào (phòng có quái sẽ tự khóa cửa qua WaveSpawner).
    /// - Chỉ bật phòng đang có người chơi và các phòng kề; phòng xa bị tắt (SetActive) để tiết kiệm hiệu năng.
    /// Khi đứng trong hành lang thì giữ phòng cũ là phòng hiện tại (hành lang luôn bật).
    /// Co-op (T18): tập phòng "đang có người" là hợp của các phòng có người chơi.
    /// </summary>
    public sealed class RoomManager : MonoBehaviour
    {
        [Tooltip("Người chơi phải vào sâu chừng này mét mới tính là đã vào phòng.")]
        [SerializeField] private float _enterInset = 0.75f;
        [SerializeField] private bool _cullDistantRooms = true;

        private readonly List<RoomInstance> _rooms = new();
        private readonly HashSet<RoomInstance> _occupied = new();
        private readonly HashSet<RoomInstance> _shouldBeActive = new();
        private readonly Dictionary<Health, RoomInstance> _lastRoomOf = new();
        private readonly HashSet<GameObject> _partyBlocked = new();

        /// <summary>Bán kính vùng cửa (m) tính từ ô cửa: đứng trong đây = bỏ phiếu đi qua cửa (co-op).</summary>
        public const float DoorZone = 2.2f;

        public RoomInstance Current { get; private set; }
        public IReadOnlyList<RoomInstance> Rooms => _rooms;

        public void Bind(IEnumerable<RoomInstance> rooms, RoomInstance start)
        {
            _rooms.Clear();
            _partyBlocked.Clear();
            _rooms.AddRange(rooms);
            _lastRoomOf.Clear();
            Current = start;
            RefreshActivation(force: true);
        }

        public void Clear()
        {
            _partyBlocked.Clear();
            _rooms.Clear();
            _lastRoomOf.Clear();
            Current = null;
        }

        private void Update()
        {
            if (_rooms.Count == 0) return;
            _occupied.Clear();
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null) continue;
                RoomInstance room = FindRoom(p.transform.position);
                if (room != null)
                {
                    _lastRoomOf[p] = room;
                    room.NotifyEntered();
                    if (!p.IsProxy || Current == null) Current = room;
                }
                if (_lastRoomOf.TryGetValue(p, out RoomInstance last)) _occupied.Add(last);
            }
            if (_occupied.Count == 0 && Current != null) _occupied.Add(Current);
            RefreshActivation(force: false);
        }

        // ================= Luật cửa co-op (T18) =================

        private void LateUpdate()
        {
            if (_rooms.Count == 0) return;
            bool party = Village.PartySession.Active;
            foreach (RoomInstance r in _rooms)
            {
                if (r == null || r.Sockets == null) continue;
                foreach (DoorSocket s in r.Sockets)
                {
                    if (s == null || !s.IsUsed || s.Gate == null) continue;
                    RoomInstance n = r.NeighborAt(s.Direction);
                    // Co-op: cửa sang phòng chưa ai vào bị chặn; cả đội đi qua cùng lúc (PartyMove).
                    bool block = party && n != null && !n.IsVisited;
                    if (block) { if (!s.Gate.activeSelf) s.Gate.SetActive(true); _partyBlocked.Add(s.Gate); }
                    else if (_partyBlocked.Remove(s.Gate)) s.Gate.SetActive(false);
                }
            }
            if (party) RequestDoorVote();
        }

        private void RequestDoorVote()
        {
            Health local = CombatRegistry.LocalPlayer;
            RoomInstance cur = Current;
            if (local == null || local.IsDead || cur == null || cur.Node == null) return;
            if (cur.HasCombat && !cur.IsCleared) return;
            foreach (DoorSocket s in cur.Sockets)
            {
                if (s == null || !s.IsUsed) continue;
                RoomInstance n = cur.NeighborAt(s.Direction);
                if (n == null || n.IsVisited) continue;
                Vector3 d = local.transform.position - s.Doorway;
                d.y = 0f;
                if (d.sqrMagnitude > DoorZone * DoorZone) continue;
                PartyVote.Request(PartyVote.DoorCode(cur.Node.Id, s.Direction));
                InteractPrompt.Request($"Cửa phòng mới · cả đội cùng đứng {PartyVote.TeamSeconds:0} s, hoặc một người đứng {PartyVote.SoloSeconds:0} s", 20);
                return;
            }
        }

        /// <summary>
        /// Kéo cả đội qua cửa (mọi máy cùng gọi theo lệnh của Master): nhân vật cục bộ – kể cả đang gục / hồn ma –
        /// được đặt vào phòng bên kia, ngay sau ô cửa.
        /// </summary>
        public bool PartyMove(int roomId, DoorMask dir)
        {
            RoomInstance from = null;
            foreach (RoomInstance r in _rooms) if (r != null && r.Node != null && r.Node.Id == roomId) { from = r; break; }
            RoomInstance to = from != null ? from.NeighborAt(dir) : null;
            if (to == null) return false;
            if (!to.gameObject.activeSelf) to.gameObject.SetActive(true);
            DoorSocket entry = to.SocketFor(FloorManager.Opposite(dir));
            Vector3 doorway = entry != null ? entry.Doorway : to.transform.position;
            Vector3 inward = to.transform.position - doorway;
            inward.y = 0f;
            inward = inward.sqrMagnitude > 0.01f ? inward.normalized : Vector3.zero;
            Vector3 target = doorway + inward * 2.5f;
            target.y = to.transform.position.y + 0.05f;
            Health local = CombatRegistry.LocalPlayer;
            if (local != null && local.TryGetComponent(out PlayerController pc)) pc.Teleport(target);
            Current = to;
            to.NotifyEntered();
            return true;
        }

        private RoomInstance FindRoom(Vector3 position)
        {
            // Ưu tiên phòng hiện tại và phòng kề (đang bật) trước khi duyệt hết.
            if (Current != null && Current.Contains(position, _enterInset)) return Current;
            foreach (RoomInstance r in _rooms)
                if (r != null && r.Contains(position, _enterInset)) return r;
            return null;
        }

        private void RefreshActivation(bool force)
        {
            if (!_cullDistantRooms) return;
            _shouldBeActive.Clear();
            if (_occupied.Count == 0 && Current != null) _occupied.Add(Current);
            foreach (RoomInstance r in _occupied)
            {
                _shouldBeActive.Add(r);
                foreach (RoomInstance n in r.Neighbors) if (n != null) _shouldBeActive.Add(n);
            }
            foreach (RoomInstance r in _rooms)
            {
                if (r == null) continue;
                bool on = _shouldBeActive.Contains(r);
                if (force || r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
            }
        }

        public int ActiveRoomCount
        {
            get
            {
                int n = 0;
                foreach (RoomInstance r in _rooms) if (r != null && r.gameObject.activeSelf) n++;
                return n;
            }
        }
    }
}
