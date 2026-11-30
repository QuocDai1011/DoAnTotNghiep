using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Enemies;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>Phát khi người chơi bước vào một phòng (minimap, nhạc nền sau này nghe sự kiện này).</summary>
    public readonly struct RoomEntered : IEvent
    {
        public readonly RoomInstance Room;
        public RoomEntered(RoomInstance room) => Room = room;
    }

    /// <summary>Nội dung phòng cần seed riêng (cửa hàng, suối...): phòng gọi khi được ghép vào tầng.</summary>
    public interface IRoomContent
    {
        void SetupContent(RoomInstance room, int lootSeed);
    }

    /// <summary>
    /// Trận đặc biệt của phòng thay cho đợt quái (trận boss). Phòng gọi <see cref="BeginEncounter"/> khi người chơi bước vào,
    /// trận tự khóa/mở cửa và báo <see cref="Completed"/> khi xong.
    /// </summary>
    public interface IRoomEncounter
    {
        void Configure(GameObject[] doors, int seed);
        void BeginEncounter();
        bool IsCompleted { get; }
        event Action Completed;
    }

    /// <summary>
    /// Một phòng đã được đặt vào tầng (gắn trên root prefab phòng mẫu). Giữ 4 khe cửa, điểm xuất hiện quái,
    /// WaveSpawner (nếu là phòng có quái) và NavMeshSurface nướng sẵn trong prefab.
    /// Vào phòng → WaveSpawner khóa cửa; dọn sạch → mở cửa, hiện biểu tượng phòng kế tiếp trên từng cửa.
    /// Phòng không có quái (Bắt đầu, Rương, Cửa hàng...) được tính là dọn sạch ngay khi bước vào.
    /// </summary>
    public sealed class RoomInstance : MonoBehaviour
    {
        [SerializeField] private float _size = 12f;
        [SerializeField] private DoorSocket[] _sockets;
        [SerializeField] private Transform[] _spawnPoints;
        [SerializeField] private WaveSpawner _spawner;
        [Tooltip("Hiện khi phòng được dọn sạch (cổng xuống tầng ở phòng Boss).")]
        [SerializeField] private GameObject _revealOnClear;

        private readonly Dictionary<DoorMask, RoomInstance> _neighbors = new();
        private bool _entered;

        public RoomNode Node { get; private set; }
        public RoomTemplate Template { get; private set; }
        public float Size => _size;
        public bool IsCleared { get; private set; }
        /// <summary>Người chơi đã bước vào (minimap hiện phòng đã khám phá).</summary>
        public bool IsVisited => _entered;
        public bool HasCombat => (_spawner != null && _plannedWaves > 0) || Encounter != null;
        public IRoomEncounter Encounter { get; private set; }
        public WaveSpawner Spawner => _spawner;
        public IReadOnlyList<DoorSocket> Sockets => _sockets;
        public IEnumerable<RoomInstance> Neighbors => _neighbors.Values;

        private int _plannedWaves;

        public event Action<RoomInstance> Cleared;

        public void Setup(RoomNode node, RoomTemplate template, List<Wave> waves, int seed, int lootSeed = 0)
        {
            Node = node;
            Template = template;
            _plannedWaves = waves?.Count ?? 0;
            name = $"Room_{node.Id:00}_{node.Type}";

            var gates = new List<GameObject>(4);
            foreach (DoorSocket s in _sockets)
            {
                bool used = (node.Doors & s.Direction) != 0;
                s.Configure(used);
                if (used && s.Gate != null) gates.Add(s.Gate);
            }

            if (_spawner != null)
            {
                _spawner.Configure(waves, seed, _spawnPoints, gates.ToArray(), new Vector3(_size, 4f, _size));
                _spawner.Cleared -= OnSpawnerCleared;
                _spawner.Cleared += OnSpawnerCleared;
                _spawner.enabled = _plannedWaves > 0;
            }
            foreach (IRoomContent content in GetComponentsInChildren<IRoomContent>(true)) content.SetupContent(this, lootSeed);
            Encounter = GetComponentInChildren<IRoomEncounter>(true);
            if (Encounter != null)
            {
                Encounter.Configure(gates.ToArray(), seed);
                Encounter.Completed -= OnEncounterCompleted;
                Encounter.Completed += OnEncounterCompleted;
            }
            if (_revealOnClear != null) _revealOnClear.SetActive(false);
            IsCleared = false;
            _entered = false;
        }

        private void OnEncounterCompleted()
        {
            MarkCleared();
            EventBus.Publish(new RoomCleared((Component)Encounter));
        }

        public void SetNeighbor(DoorMask direction, RoomInstance room) => _neighbors[direction] = room;

        public RoomInstance NeighborAt(DoorMask direction) => _neighbors.TryGetValue(direction, out RoomInstance r) ? r : null;

        public DoorSocket SocketFor(DoorMask direction)
        {
            foreach (DoorSocket s in _sockets) if (s.Direction == direction) return s;
            return null;
        }

        /// <summary>Điểm trong phòng (mặt phẳng ngang) có nằm trong sàn không, trừ lề <paramref name="inset"/>.</summary>
        public bool Contains(Vector3 worldPos, float inset = 0f)
        {
            Vector3 local = worldPos - transform.position;
            float half = _size * 0.5f - inset;
            return Mathf.Abs(local.x) <= half && Mathf.Abs(local.z) <= half;
        }

        /// <summary>RoomManager gọi khi người chơi bước vào phòng.</summary>
        /// <summary>
        /// Đánh dấu đã có người vào mà không chạy sự kiện vào phòng (co-op T19: người vào lại giữa run nhận danh sách
        /// phòng nhóm đã đi qua từ Master, để luật cửa không chặn các phòng đó).
        /// </summary>
        public void MarkVisitedQuiet() => _entered = true;

        public void NotifyEntered()
        {
            if (_entered) return;
            _entered = true;
            EventBus.Publish(new RoomEntered(this));
            if (Encounter != null) Encounter.BeginEncounter();
            else if (!HasCombat) MarkCleared(); // WaveSpawner tự khóa cửa khi người chơi vào sâu trong phòng
        }

        private void OnSpawnerCleared() => MarkCleared();

        private void MarkCleared()
        {
            if (IsCleared) return;
            IsCleared = true;
            foreach (var kv in _neighbors)
            {
                DoorSocket s = SocketFor(kv.Key);
                if (s != null && kv.Value != null && kv.Value.Node != null) s.ShowIcon(kv.Value.Node.Type);
            }
            if (_revealOnClear != null) _revealOnClear.SetActive(true);
            Cleared?.Invoke(this);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.35f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.1f, new Vector3(_size, 0.2f, _size));
        }
#endif
    }
}
