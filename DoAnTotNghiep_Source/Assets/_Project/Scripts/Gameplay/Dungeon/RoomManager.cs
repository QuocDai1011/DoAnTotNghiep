using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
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

        public RoomInstance Current { get; private set; }
        public IReadOnlyList<RoomInstance> Rooms => _rooms;

        public void Bind(IEnumerable<RoomInstance> rooms, RoomInstance start)
        {
            _rooms.Clear();
            _rooms.AddRange(rooms);
            _lastRoomOf.Clear();
            Current = start;
            RefreshActivation(force: true);
        }

        public void Clear()
        {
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
