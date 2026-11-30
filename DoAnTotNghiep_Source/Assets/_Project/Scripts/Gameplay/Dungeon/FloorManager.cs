using System.Collections.Generic;
using System.Diagnostics;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Player;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>Một tầng vừa được ghép xong.</summary>
    /// <summary>Qua cổng của tầng cuối: run thắng.</summary>
    public readonly struct FinalFloorCleared : IEvent
    {
        public readonly int Floor;
        public FinalFloorCleared(int floor) => Floor = floor;
    }

    public readonly struct FloorBuilt : IEvent
    {
        public readonly FloorManager Manager;
        public FloorBuilt(FloorManager manager) => Manager = manager;
    }

    /// <summary>
    /// Ghép một tầng từ seed (TDD mục 6, bước 4–5):
    /// 1) DungeonGenerator sinh đồ thị phòng từ FloorSeed.
    /// 2) Mỗi ô chọn một phòng mẫu cùng loại (theo trọng số, seed riêng), đặt tại (x × 30 m, z × 30 m).
    ///    Mẫu nào cũng có 4 khe cửa: cửa dùng thì mở, cửa thừa xây tường chắn.
    /// 3) Nối hai cửa đối diện bằng hành lang ngắn. NavMesh đã nướng sẵn trong từng phòng mẫu, không cần nướng lại.
    /// 4) Phòng có quái lập đợt từ ngân sách độ khó với SpawnSeed của phòng.
    /// Mọi Instantiate diễn ra lúc nạp tầng, không có trong lúc chiến đấu.
    /// </summary>
    public sealed class FloorManager : MonoBehaviour
    {
        [Tooltip("Cấu hình dùng khi tầng không có trong danh sách theo tầng bên dưới.")]
        [SerializeField] private FloorConfig _config;
        [Tooltip("Cấu hình theo tầng: phần tử 0 = Tầng 1, 1 = Tầng 2...")]
        [SerializeField] private FloorConfig[] _floorConfigs;
        [Tooltip("Seed của run. 0 = ngẫu nhiên mỗi lần Play.")]
        [SerializeField] private int _runSeed;
        [SerializeField, Min(1)] private int _startFloor = 1;
        [SerializeField] private RoomManager _roomManager;
        [SerializeField] private PlayerController _player;
        [SerializeField] private bool _buildOnStart = true;
        [Header("Hành lang")]
        [SerializeField] private Material _corridorFloor;
        [SerializeField] private Material _corridorWall;
        [SerializeField] private float _corridorWidth = 3f;
        [SerializeField] private float _wallHeight = 2.2f;
        [SerializeField] private bool _debugOverlay = true;
        [Tooltip("Tầng cuối của run: qua cổng sau boss tầng này là thắng. T12: 2 (Hang Pha Lê), T13: 3.")]
        [SerializeField, Min(1)] private int _finalFloor = 1;

        private readonly List<RoomInstance> _rooms = new();
        private readonly Dictionary<int, RoomInstance> _byId = new();
        private Transform _root;
        private bool _exitPending;
        private bool _lightingCaptured;
        private Color _defaultSunColor, _defaultAmbient;
        private float _defaultSunIntensity;
        private Light _sun;
        private UnityEngine.Rendering.AmbientMode _defaultAmbientMode;

        public RunContext Run { get; private set; }
        public int Floor { get; private set; }
        public GenerationResult Generation { get; private set; }
        public RoomGraph Graph => Generation?.Graph;
        public IReadOnlyList<RoomInstance> Rooms => _rooms;
        public RoomManager RoomManager => _roomManager;
        public double LastBuildMs { get; private set; }
        /// <summary>Cấu hình mặc định (khi tầng không có cấu hình riêng). Gán = dùng cho mọi tầng (test).</summary>
        public FloorConfig Config { get => _config; set { _config = value; _floorConfigs = null; } }
        /// <summary>Cấu hình của tầng đang chơi.</summary>
        public FloorConfig CurrentConfig { get; private set; }
        public IReadOnlyList<FloorConfig> FloorConfigs => _floorConfigs;
        public int FinalFloor { get => _finalFloor; set => _finalFloor = Mathf.Max(1, value); }
        public bool DebugOverlay { get => _debugOverlay; set => _debugOverlay = value; }

        public RoomInstance RoomOf(RoomNode node) => node != null && _byId.TryGetValue(node.Id, out RoomInstance r) ? r : null;

        private void Awake()
        {
            if (_roomManager == null) _roomManager = GetComponent<RoomManager>();
        }

        private void OnEnable() => EventBus.Subscribe<FloorExitRequested>(OnExitRequested);
        private void OnDisable() => EventBus.Unsubscribe<FloorExitRequested>(OnExitRequested);

        private void Start()
        {
            if (!_buildOnStart) return;
            int pending = RunLaunch.ConsumeSeed(); // co-op: seed chung do chủ phòng gửi (T16)
            int floor = RunLaunch.ConsumeFloor();  // co-op: vào lại giữa run → tầng hiện tại của nhóm (T19)
            StartRun(_runSeed != 0 ? _runSeed : pending, floor);
        }

        public void StartRun(int runSeed) => StartRun(runSeed, 0);

        public void StartRun(int runSeed, int startFloor)
        {
            Run = runSeed != 0 ? new RunContext(runSeed) : RunContext.CreateRandom();
            Build(startFloor > 0 ? startFloor : _startFloor);
        }

        public void SetPlayer(PlayerController player) => _player = player;

        private void OnExitRequested(FloorExitRequested _) => _exitPending = true;

        private void LateUpdate()
        {
            // Đổi tầng ở cuối khung hình để không hủy phòng giữa lúc các script khác đang chạy.
            if (!_exitPending) return;
            _exitPending = false;
            if (Floor >= _finalFloor) { EventBus.Publish(new FinalFloorCleared(Floor)); return; }
            Build(Floor + 1);
        }

        public FloorConfig ConfigFor(int floor)
        {
            if (_floorConfigs != null && floor >= 1 && floor <= _floorConfigs.Length && _floorConfigs[floor - 1] != null)
                return _floorConfigs[floor - 1];
            return _config;
        }

        public void Build(int floor)
        {
            FloorConfig cfg = ConfigFor(floor);
            if (cfg == null) { Debug.LogError("[FloorManager] Chưa gán FloorConfig.", this); return; }
            Run ??= RunContext.CreateRandom();
            var sw = Stopwatch.StartNew();

            Teardown();
            Floor = floor;
            CurrentConfig = cfg;
            EnemyScaling.Set(cfg.EnemyHealthMultiplier, cfg.EnemyDamageMultiplier);
            ApplyLighting(cfg);
            Generation = DungeonGenerator.Generate(Run.FloorSeed(floor), cfg);
            if (!Generation.IsValid)
                Debug.LogWarning($"[FloorManager] Tầng {floor} không hợp lệ sau {Generation.Attempts} lần: {string.Join("; ", Generation.Violations)}", this);

            _root = new GameObject($"Floor_{floor}").transform;
            _root.SetParent(transform, false);

            // Seed riêng cho việc chọn phòng mẫu, để thêm mẫu mới không làm đổi bố cục.
            var templateRng = new SeededRandom(SeedHash.Combine(Run.FloorSeed(floor), 7));
            float cell = cfg.CellSize;

            foreach (RoomNode node in Graph.Rooms)
            {
                RoomTemplate template = PickTemplate(node.Type, templateRng);
                if (template == null || template.Prefab == null)
                {
                    Debug.LogError($"[FloorManager] Không có phòng mẫu cho loại {node.Type}.", this);
                    continue;
                }
                Vector3 pos = new(node.Cell.x * cell, 0f, node.Cell.y * cell);
                GameObject go = Instantiate(template.Prefab, pos, Quaternion.identity, _root);
                var room = go.GetComponent<RoomInstance>();
                int spawnSeed = Run.SpawnSeed(floor, node.Id);
                List<Wave> waves = WaveBudgetPlanner.PlanRoom(new SeededRandom(spawnSeed), template, cfg);
                room.Setup(node, template, waves, spawnSeed, Run.LootSeed(floor, node.Id));
                if (room.Spawner != null && waves.Count > 0)
                {
                    // Tinh anh (T15): phòng Tinh anh mỗi đợt 1 con; phòng thường theo tỉ lệ của tầng (Tầng 2–3: 10%).
                    int eliteSeed = SeedHash.Combine(spawnSeed, 991);
                    var eliteRng = new SeededRandom(eliteSeed);
                    if (node.Type == RoomType.Elite) room.Spawner.ConfigureElites(true, -1, eliteSeed);
                    else if (eliteRng.Value < cfg.EliteRoomChance) room.Spawner.ConfigureElites(false, waves.Count - 1, eliteSeed);
                    else room.Spawner.ConfigureElites(false, -1, eliteSeed);
                }
                _rooms.Add(room);
                _byId[node.Id] = room;
            }

            // Hàng xóm + hành lang (mỗi cạnh một lần).
            foreach (RoomNode node in Graph.Rooms)
            {
                RoomInstance a = RoomOf(node);
                if (a == null) continue;
                foreach (RoomNode n in node.Neighbors)
                {
                    RoomInstance b = RoomOf(n);
                    if (b == null) continue;
                    a.SetNeighbor(RoomGraph.DoorTowards(node.Cell, n.Cell), b);
                    if (n.Id > node.Id) BuildCorridor(a, b, RoomGraph.DoorTowards(node.Cell, n.Cell));
                }
            }

            RoomInstance start = RoomOf(Graph.Start);
            _roomManager.Bind(_rooms, start);
            if (_player != null && start != null) _player.Teleport(start.transform.position + new Vector3(0f, 0.05f, -1f));

            sw.Stop();
            LastBuildMs = sw.Elapsed.TotalMilliseconds;
            Debug.Log($"[FloorManager] Tầng {floor} · run seed {Run.RunSeed} · seed tầng {Generation.Graph.Seed} · {_rooms.Count} phòng · ghép trong {LastBuildMs:0.0} ms");
            EventBus.Publish(new FloorBuilt(this));
        }

        private RoomTemplate PickTemplate(RoomType type, SeededRandom rng)
        {
            var candidates = new List<RoomTemplate>();
            if (CurrentConfig.Templates != null)
                foreach (RoomTemplate t in CurrentConfig.Templates)
                    if (t != null && t.Type == type && t.Prefab != null && t.Weight > 0f) candidates.Add(t);
            if (candidates.Count == 0) return null;
            return rng.WeightedPick(candidates, t => t.Weight);
        }

        private void BuildCorridor(RoomInstance a, RoomInstance b, DoorMask dirFromA)
        {
            DoorSocket sa = a.SocketFor(dirFromA);
            DoorSocket sb = b.SocketFor(Opposite(dirFromA));
            if (sa == null || sb == null) return;
            Vector3 p0 = sa.Doorway, p1 = sb.Doorway;
            p0.y = p1.y = 0f;
            Vector3 axis = p1 - p0;
            float length = axis.magnitude;
            if (length < 0.05f) return;
            axis /= length;
            Quaternion rot = Quaternion.LookRotation(axis);
            Vector3 mid = (p0 + p1) * 0.5f;

            var corridor = new GameObject($"Corridor_{a.Node.Id}_{b.Node.Id}").transform;
            corridor.SetParent(_root, false);
            corridor.SetPositionAndRotation(mid, rot);
            // Phủ thêm 0,5 m vào mỗi đầu để không hở khe ở chỗ nối với khe cửa.
            Block(corridor, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(_corridorWidth, 1f, length + 1f), CorridorFloor);
            float side = _corridorWidth * 0.5f + 0.5f;
            Block(corridor, "Wall_L", new Vector3(-side, _wallHeight * 0.5f, 0f), new Vector3(1f, _wallHeight, length), CorridorWall);
            Block(corridor, "Wall_R", new Vector3(side, _wallHeight * 0.5f, 0f), new Vector3(1f, _wallHeight, length), CorridorWall);
        }

        private static GameObject Block(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = Combat.PhysicsLayers.Environment;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static DoorMask Opposite(DoorMask d) => d switch
        {
            DoorMask.North => DoorMask.South,
            DoorMask.South => DoorMask.North,
            DoorMask.East => DoorMask.West,
            DoorMask.West => DoorMask.East,
            _ => DoorMask.None,
        };

        private Material CorridorFloor => CurrentConfig != null && CurrentConfig.CorridorFloor != null ? CurrentConfig.CorridorFloor : _corridorFloor;
        private Material CorridorWall => CurrentConfig != null && CurrentConfig.CorridorWall != null ? CurrentConfig.CorridorWall : _corridorWall;

        /// <summary>Đổi màu đèn mặt trời + ánh sáng môi trường theo tầng; tầng không đổi thì trả về ánh sáng gốc của scene.</summary>
        private void ApplyLighting(FloorConfig cfg)
        {
            if (!_lightingCaptured)
            {
                _lightingCaptured = true;
                _sun = RenderSettings.sun;
                if (_sun == null)
                    foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional) { _sun = l; break; }
                if (_sun != null) { _defaultSunColor = _sun.color; _defaultSunIntensity = _sun.intensity; }
                _defaultAmbient = RenderSettings.ambientLight;
                _defaultAmbientMode = RenderSettings.ambientMode;
            }
            bool over = cfg.OverrideLighting;
            if (_sun != null)
            {
                _sun.color = over ? cfg.SunColor : _defaultSunColor;
                _sun.intensity = over ? cfg.SunIntensity : _defaultSunIntensity;
            }
            RenderSettings.ambientMode = over ? UnityEngine.Rendering.AmbientMode.Flat : _defaultAmbientMode;
            RenderSettings.ambientLight = over ? cfg.AmbientColor : _defaultAmbient;
        }

        private void Teardown()
        {
            _roomManager?.Clear();
            PoolService.ClearAll();
            AttackTokens.Clear();
            _rooms.Clear();
            _byId.Clear();
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GUIStyle _style;

        private void OnGUI()
        {
            if (!MushroomHollow.Core.DebugOverlay.Visible) return; // F1 bật/tắt
            if (!_debugOverlay || Graph == null) return;
            _style ??= new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.UpperLeft, richText = true };
            RoomInstance cur = _roomManager != null ? _roomManager.Current : null;
            int cleared = 0;
            foreach (RoomInstance r in _rooms) if (r != null && r.IsCleared) cleared++;
            string text = $"<b>Tầng {Floor} – {CurrentConfig?.DisplayName}</b> · run seed {Run.RunSeed}\n" +
                          $"Phòng hiện tại: {(cur != null ? cur.Node.Type + " #" + cur.Node.Id : "-")}\n" +
                          $"Đã dọn {cleared}/{_rooms.Count} · đang bật {_roomManager?.ActiveRoomCount} phòng\n" +
                          $"Ghép tầng: {LastBuildMs:0.0} ms";
            GUI.Box(new Rect(Screen.width - 280f, 40f, 270f, 76f), text, _style);
        }
#endif
    }
}
