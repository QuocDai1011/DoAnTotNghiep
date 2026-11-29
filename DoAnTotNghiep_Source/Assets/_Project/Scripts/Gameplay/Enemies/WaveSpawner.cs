using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    [Serializable]
    public sealed class WaveEntry
    {
        public EnemyDefinition Enemy;
        [Min(1)] public int Count = 1;
    }

    [Serializable]
    public sealed class Wave
    {
        public List<WaveEntry> Entries = new();
        [Tooltip("Nghỉ trước đợt này (s).")]
        [Min(0f)] public float DelayBefore = 1f;
    }

    public enum RoomCombatState : byte { Idle, Running, Cleared }

    public readonly struct RoomCombatStarted : IEvent
    {
        public readonly WaveSpawner Room;
        public RoomCombatStarted(WaveSpawner room) => Room = room;
    }

    public readonly struct RoomWaveStarted : IEvent
    {
        public readonly WaveSpawner Room;
        public readonly int WaveIndex;
        public readonly int WaveCount;
        public RoomWaveStarted(WaveSpawner room, int index, int count) { Room = room; WaveIndex = index; WaveCount = count; }
    }

    /// <summary>Một phòng có quái vừa được dọn sạch. <see cref="Room"/> là WaveSpawner hoặc trận boss (nằm trong RoomInstance).</summary>
    public readonly struct RoomCleared : IEvent
    {
        public readonly Component Room;
        public RoomCleared(Component room) => Room = room;
    }

    /// <summary>
    /// Đợt quái trong một phòng chiến đấu (GDD mục 6): người chơi bước vào thì cửa khóa,
    /// quái ra theo từng đợt tại các điểm xuất hiện (chọn theo seed), dọn sạch đợt cuối thì cửa mở.
    /// Mọi quái lấy từ pool, được tạo sẵn (prewarm) lúc nạp phòng để không gọi Instantiate giữa trận.
    /// T6: RoomManager sẽ tạo đợt từ "ngân sách độ khó" thay vì danh sách cố định.
    /// </summary>
    public sealed class WaveSpawner : MonoBehaviour, IEnemyGroup
    {
        [SerializeField] private List<Wave> _waves = new();
        [SerializeField] private Transform[] _spawnPoints;
        [Tooltip("Seed của phòng. T5: lấy từ seed của run + id phòng.")]
        [SerializeField] private int _seed = 12345;
        [Header("Kích hoạt")]
        [SerializeField] private bool _startWhenPlayerEnters = true;
        [Tooltip("Vùng phòng (tính từ tâm object). Người chơi vào vùng này thì bắt đầu.")]
        [SerializeField] private Vector3 _roomSize = new(14f, 4f, 14f);
        [Tooltip("Người chơi phải vào sâu trong phòng ít nhất chừng này mét (để không kẹt ở cửa).")]
        [SerializeField] private float _entryInset = 1.5f;
        [Header("Cửa (bật = chặn lối) ")]
        [SerializeField] private GameObject[] _doors;
        [SerializeField] private bool _debugOverlay = true;

        private readonly List<EnemyBrain> _alive = new();
        private readonly List<Transform> _pointBuffer = new();
        private SeededRandom _rng;
        private int _waveIndex = -1;
        private bool _eliteEveryWave;
        private int _eliteWave = -1;
        private SeededRandom _eliteRng;
        private readonly List<EnemyBrain> _spawnedThisWave = new();

        /// <summary>Số tinh anh đã xuất hiện trong phòng (test, thống kê).</summary>
        public int ElitesSpawned { get; private set; }

        /// <summary>
        /// Quái tinh anh (T15): phòng Tinh anh – mỗi đợt 1 con; phòng thường từ Tầng 2 – 10% số phòng có 1 con ở đợt <paramref name="singleWave"/>.
        /// Con nào thành tinh anh và thuộc tính nào chọn theo seed của phòng.
        /// </summary>
        public void ConfigureElites(bool everyWave, int singleWave, int seed)
        {
            _eliteEveryWave = everyWave;
            _eliteWave = singleWave;
            _eliteRng = new SeededRandom(seed);
            ElitesSpawned = 0;
        }
        private float _nextWaveAt = -1f;

        public RoomCombatState State { get; private set; }
        public int WaveIndex => _waveIndex;
        public int WaveCount => _waves.Count;
        public int AliveCount => _alive.Count;
        public IReadOnlyList<EnemyBrain> Alive => _alive;

        public event Action<int> WaveStarted;
        public event Action Cleared;
        /// <summary>Có quái mới thuộc phòng (đợt mới, slime con...). Co-op: Master gán ô trong ảnh chụp phòng.</summary>
        public event Action<WaveSpawner, EnemyBrain> EnemyRegistered;

        /// <summary>
        /// Co-op (T17): ở máy không phải Master, phòng không tự bắt đầu / sinh quái / kết thúc – làm theo
        /// <see cref="PuppetSync"/> do ảnh chụp phòng gọi; quái là con rối do mạng sinh ra.
        /// </summary>
        public bool IsPuppet { get; set; }

        private void Awake()
        {
            _rng = new SeededRandom(_seed);
            SetDoors(false);
            Prewarm();
        }

        /// <summary>
        /// Nạp đợt quái lúc chạy (bộ ghép phòng T6 lập đợt từ ngân sách độ khó). Gọi trước khi người chơi vào phòng.
        /// </summary>
        public void Configure(List<Wave> waves, int seed, Transform[] spawnPoints, GameObject[] doors, Vector3 roomSize)
        {
            _waves = waves ?? new List<Wave>();
            _seed = seed;
            _rng = new SeededRandom(seed);
            if (spawnPoints != null) _spawnPoints = spawnPoints;
            _doors = doors;
            _roomSize = roomSize;
            _debugOverlay = false;
            State = RoomCombatState.Idle;
            _waveIndex = -1;
            _nextWaveAt = -1f;
            _alive.Clear();
            SetDoors(false);
            Prewarm();
        }

        /// <summary>Hiện dòng chữ trạng thái đợt quái ở giữa màn hình (debug).</summary>
        public bool DebugOverlay { get => _debugOverlay; set => _debugOverlay = value; }

        /// <summary>Tạo sẵn đủ quái cho đợt đông nhất (cả slime con nếu có tách đôi).</summary>
        private void Prewarm()
        {
            var need = new Dictionary<GameObject, int>();
            foreach (Wave wave in _waves)
            {
                var perWave = new Dictionary<GameObject, int>();
                foreach (WaveEntry e in wave.Entries)
                {
                    if (e.Enemy == null || e.Enemy.Prefab == null) continue;
                    Add(perWave, e.Enemy.Prefab, e.Count);
                    if (e.Enemy.Prefab.TryGetComponent(out SlimeSplit split) && split.ChildPrefab != null)
                        Add(perWave, split.ChildPrefab.gameObject, e.Count * split.Count);
                    if (e.Enemy.Prefab.TryGetComponent(out MotherMoldBrood brood) && brood.ChildPrefab != null)
                    {
                        Add(perWave, brood.ChildPrefab.gameObject, e.Count * brood.MaxAlive); // Mẹ Đẻ Mốc
                        if (brood.ChildPrefab.TryGetComponent(out SlimeSplit childSplit) && childSplit.ChildPrefab != null)
                            Add(perWave, childSplit.ChildPrefab.gameObject, e.Count * brood.MaxAlive * childSplit.Count);
                    }
                }
                foreach (var kv in perWave) need[kv.Key] = Mathf.Max(need.TryGetValue(kv.Key, out int n) ? n : 0, kv.Value);
            }
            foreach (var kv in need) PoolService.Prewarm(kv.Key, kv.Value);

            static void Add(Dictionary<GameObject, int> d, GameObject k, int v) => d[k] = (d.TryGetValue(k, out int n) ? n : 0) + v;
        }

        private void Update()
        {
            if (IsPuppet) return;
            switch (State)
            {
                case RoomCombatState.Idle:
                    if (_startWhenPlayerEnters && AnyPlayerInside()) Begin();
                    break;
                case RoomCombatState.Running:
                    _alive.RemoveAll(e => e == null || !e.isActiveAndEnabled || e.Health.IsDead);
                    if (_nextWaveAt >= 0f)
                    {
                        if (Time.time >= _nextWaveAt) { _nextWaveAt = -1f; SpawnWave(_waveIndex); }
                    }
                    else if (_alive.Count == 0)
                    {
                        if (_waveIndex + 1 < _waves.Count) ScheduleWave(_waveIndex + 1);
                        else Clear();
                    }
                    break;
            }
        }

        /// <summary>Bắt đầu trận trong phòng (khóa cửa, đợt 1).</summary>
        public void Begin()
        {
            if (State != RoomCombatState.Idle) return;
            State = RoomCombatState.Running;
            SetDoors(true);
            EventBus.Publish(new RoomCombatStarted(this));
            if (_waves.Count == 0) { Clear(); return; }
            ScheduleWave(0);
        }

        private void ScheduleWave(int index)
        {
            _waveIndex = index;
            _nextWaveAt = Time.time + _waves[index].DelayBefore;
        }

        private void SpawnWave(int index)
        {
            Wave wave = _waves[index];
            _pointBuffer.Clear();
            if (_spawnPoints != null) foreach (Transform p in _spawnPoints) if (p != null) _pointBuffer.Add(p);
            _rng.Shuffle(_pointBuffer);

            int slot = 0;
            _spawnedThisWave.Clear();
            foreach (WaveEntry e in wave.Entries)
            {
                if (e.Enemy == null || e.Enemy.Prefab == null) continue;
                for (int i = 0; i < e.Count; i++, slot++)
                {
                    Vector3 pos = transform.position;
                    if (_pointBuffer.Count > 0)
                    {
                        pos = _pointBuffer[slot % _pointBuffer.Count].position;
                        if (slot >= _pointBuffer.Count) // nhiều quái hơn điểm xuất hiện: lệch ra một chút
                            pos += new Vector3(_rng.Range(-1f, 1f), 0f, _rng.Range(-1f, 1f));
                    }
                    Vector3 toCenter = transform.position - pos;
                    toCenter.y = 0f;
                    Quaternion rot = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter) : Quaternion.identity;

                    GameObject go = PoolService.Spawn(e.Enemy.Prefab, pos, rot);
                    if (go.TryGetComponent(out EnemyBrain brain)) { Register(brain); _spawnedThisWave.Add(brain); }
                }
            }
            // Co-op (T18): mỗi người thêm vào nhóm → thêm 1 quái mỗi đợt (lấy lần lượt loại quái của đợt).
            int extra = EnemyScaling.ExtraEnemiesPerWave;
            for (int k = 0, guard = 0; k < extra && guard < extra + wave.Entries.Count; guard++)
            {
                WaveEntry e = wave.Entries[guard % wave.Entries.Count];
                if (e.Enemy == null || e.Enemy.Prefab == null) continue;
                Vector3 pos = _pointBuffer.Count > 0 ? _pointBuffer[(slot + k) % _pointBuffer.Count].position : transform.position;
                pos += new Vector3(_rng.Range(-1f, 1f), 0f, _rng.Range(-1f, 1f));
                GameObject go = PoolService.Spawn(e.Enemy.Prefab, pos, Quaternion.identity);
                if (go.TryGetComponent(out EnemyBrain brain)) { Register(brain); _spawnedThisWave.Add(brain); }
                k++;
            }
            if (_eliteRng != null && _spawnedThisWave.Count > 0 && (_eliteEveryWave || index == _eliteWave))
            {
                EnemyBrain pick = _eliteRng.Pick(_spawnedThisWave);
                EliteModifier.Make(pick, (EliteAffix)_eliteRng.Range(0, 4));
                ElitesSpawned++;
            }
            WaveStarted?.Invoke(index);
            EventBus.Publish(new RoomWaveStarted(this, index, _waves.Count));
        }

        public void Register(EnemyBrain enemy)
        {
            if (enemy == null || _alive.Contains(enemy)) return;
            enemy.Group = this;
            _alive.Add(enemy);
            EnemyRegistered?.Invoke(this, enemy);
        }

        /// <summary>Con rối: đưa phòng về đúng trạng thái/đợt của Master (khóa cửa, báo đợt mới, mở cửa khi dọn xong).</summary>
        public void PuppetSync(RoomCombatState state, int waveIndex)
        {
            if (State == RoomCombatState.Cleared || state == RoomCombatState.Idle) return;
            if (State == RoomCombatState.Idle)
            {
                State = RoomCombatState.Running;
                SetDoors(true);
                EventBus.Publish(new RoomCombatStarted(this));
            }
            if (waveIndex > _waveIndex && waveIndex < _waves.Count)
            {
                _waveIndex = waveIndex;
                WaveStarted?.Invoke(waveIndex);
                EventBus.Publish(new RoomWaveStarted(this, waveIndex, _waves.Count));
            }
            if (state == RoomCombatState.Cleared) Clear();
        }

        private void Clear()
        {
            State = RoomCombatState.Cleared;
            SetDoors(false);
            Cleared?.Invoke();
            EventBus.Publish(new RoomCleared(this));
        }

        private void SetDoors(bool closed)
        {
            if (_doors == null) return;
            foreach (GameObject d in _doors) if (d != null) d.SetActive(closed);
        }

        private bool AnyPlayerInside()
        {
            Vector3 half = _roomSize * 0.5f - new Vector3(_entryInset, 0f, _entryInset);
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i] == null || players[i].IsDead) continue;
                Vector3 local = transform.InverseTransformPoint(players[i].transform.position);
                if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && Mathf.Abs(local.y) <= _roomSize.y) return true;
            }
            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GUIStyle _style;

        private void OnGUI()
        {
            if (!MushroomHollow.Core.DebugOverlay.Visible) return; // F1 bật/tắt
            if (!_debugOverlay) return;
            _style ??= new GUIStyle(GUI.skin.box) { fontSize = 16, richText = true, alignment = TextAnchor.MiddleCenter };
            string text = State switch
            {
                RoomCombatState.Idle => "Phòng: bước vào để bắt đầu",
                RoomCombatState.Running when _nextWaveAt >= 0f => $"Chuẩn bị đợt {_waveIndex + 1}/{_waves.Count}...",
                RoomCombatState.Running => $"Đợt {_waveIndex + 1}/{_waves.Count} · còn <b>{_alive.Count}</b> quái",
                _ => "<color=#8f8>ĐÃ DỌN SẠCH PHÒNG · cửa đã mở</color>",
            };
            GUI.Box(new Rect(Screen.width * 0.5f - 170f, 10f, 340f, 32f), text, _style);
        }
#endif

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.4f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * _roomSize.y * 0.5f, _roomSize);
            Gizmos.matrix = Matrix4x4.identity;
            if (_spawnPoints == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
            foreach (Transform p in _spawnPoints) if (p != null) Gizmos.DrawWireSphere(p.position, 0.4f);
        }
#endif
    }
}
