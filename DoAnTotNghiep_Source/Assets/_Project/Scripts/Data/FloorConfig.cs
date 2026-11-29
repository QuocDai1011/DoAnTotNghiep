using System;
using UnityEngine;

namespace MushroomHollow.Data
{
    /// <summary>Loại phòng trong một tầng (GDD mục 6).</summary>
    public enum RoomType : byte
    {
        Start = 0,
        Combat = 1,
        Elite = 2,
        Boss = 3,
        Chest = 4,
        Shop = 5,
        Spring = 6, // Suối hồi máu
        Event = 7,
    }

    [Serializable]
    public struct RoomTypeWeight
    {
        public RoomType Type;
        [Min(0f)] public float Weight;

        public RoomTypeWeight(RoomType type, float weight)
        {
            Type = type;
            Weight = weight;
        }
    }

    /// <summary>
    /// Luật bố cục một tầng (quyết định 2): 10–12 phòng, đường chính 6–7 phòng (tính cả Bắt đầu và Boss),
    /// đúng 3 nhánh dài 1–2 phòng. Mọi con số cân bằng của bộ sinh màn nằm ở đây, không viết cứng trong code.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Floor Config", fileName = "FLR_New")]
    public sealed class FloorConfig : DefinitionBase
    {
        [Header("Đường chính (tính cả Bắt đầu và Boss)")]
        [SerializeField, Min(3)] private int _mainMin = 6;
        [SerializeField, Min(3)] private int _mainMax = 7;

        [Header("Nhánh phụ")]
        [SerializeField, Min(0)] private int _branchCount = 3;
        [SerializeField, Min(1)] private int _branchMin = 1;
        [SerializeField, Min(1)] private int _branchMax = 2;

        [Header("Tổng số phòng")]
        [SerializeField, Min(1)] private int _totalMin = 10;
        [SerializeField, Min(1)] private int _totalMax = 12;

        [Header("Phòng Tinh anh: cách Boss bao nhiêu bước trên đường chính")]
        [SerializeField, Min(1)] private int _eliteMinBeforeBoss = 1;
        [SerializeField, Min(1)] private int _eliteMaxBeforeBoss = 2;

        [Header("Cuối nhánh")]
        [Tooltip("Mỗi tầng luôn có đúng 1 Cửa hàng ở cuối một nhánh.")]
        [SerializeField] private bool _guaranteedShop = true;
        [Tooltip("Trọng số cho các ô cuối nhánh còn lại.")]
        [SerializeField] private RoomTypeWeight[] _leafWeights =
        {
            new(RoomType.Chest, 45f), new(RoomType.Event, 30f), new(RoomType.Spring, 25f),
        };

        [Header("Sinh lại")]
        [Tooltip("Vi phạm ràng buộc thì sinh lại với seed con Hash(seed, lần thử), tối đa chừng này lần.")]
        [SerializeField, Min(1)] private int _maxAttempts = 10;

        [Header("Ghép phòng (T6)")]
        [Tooltip("Khoảng cách giữa tâm hai ô lưới (m). TDD: 30 m.")]
        [SerializeField, Min(10f)] private float _cellSize = 30f;
        [SerializeField] private RoomTemplate[] _templates;

        [Header("Quái trong phòng (GDD mục 6)")]
        [SerializeField] private EnemyDefinition[] _enemies;
        [Tooltip("Ngân sách độ khó mỗi đợt (Tầng 1 = 10).")]
        [SerializeField, Min(1)] private int _waveBudget = 10;
        [SerializeField, Min(0)] private int _maxRangedPerWave = 2;
        [SerializeField, Min(0)] private int _maxSupportPerWave = 1;
        [Tooltip("GDD mục 3: máu quái ×1,0 / ×1,6 / ×2,3 theo tầng (không áp cho boss).")]
        [SerializeField, Min(0.1f)] private float _enemyHealthMultiplier = 1f;
        [Tooltip("GDD mục 3: sát thương quái ×1,0 / ×1,3 / ×1,6 theo tầng (không áp cho boss).")]
        [SerializeField, Min(0.1f)] private float _enemyDamageMultiplier = 1f;
        [Tooltip("Tỉ lệ phòng chiến đấu thường có 1 quái tinh anh (T15: Tầng 2–3 = 10%). Phòng Tinh anh luôn có mỗi đợt 1 con.")]
        [SerializeField, Range(0f, 1f)] private float _eliteRoomChance;

        [Header("Không khí của tầng")]
        [SerializeField] private string _displayName = "Rừng Nấm";
        [SerializeField] private Material _corridorFloor;
        [SerializeField] private Material _corridorWall;
        [Tooltip("Bật để đổi ánh sáng khi vào tầng (Hang Pha Lê: lạnh, tối hơn).")]
        [SerializeField] private bool _overrideLighting;
        [SerializeField] private Color _sunColor = Color.white;
        [SerializeField, Min(0f)] private float _sunIntensity = 1f;
        [SerializeField] private Color _ambientColor = new(0.5f, 0.5f, 0.5f);

        public int MainMin => _mainMin;
        public int MainMax => Mathf.Max(_mainMin, _mainMax);
        public int BranchCount => _branchCount;
        public int BranchMin => _branchMin;
        public int BranchMax => Mathf.Max(_branchMin, _branchMax);
        public int TotalMin => _totalMin;
        public int TotalMax => Mathf.Max(_totalMin, _totalMax);
        public int EliteMinBeforeBoss => _eliteMinBeforeBoss;
        public int EliteMaxBeforeBoss => Mathf.Max(_eliteMinBeforeBoss, _eliteMaxBeforeBoss);
        public bool GuaranteedShop => _guaranteedShop;
        public RoomTypeWeight[] LeafWeights => _leafWeights;
        public int MaxAttempts => _maxAttempts;
        public float CellSize => _cellSize;
        public RoomTemplate[] Templates => _templates;
        public EnemyDefinition[] Enemies => _enemies;
        public int WaveBudget => _waveBudget;
        public int MaxRangedPerWave => _maxRangedPerWave;
        public int MaxSupportPerWave => _maxSupportPerWave;
        public float EnemyHealthMultiplier => _enemyHealthMultiplier;
        public float EnemyDamageMultiplier => _enemyDamageMultiplier;
        public float EliteRoomChance => _eliteRoomChance;
        public string DisplayName => _displayName;
        public Material CorridorFloor => _corridorFloor;
        public Material CorridorWall => _corridorWall;
        public bool OverrideLighting => _overrideLighting;
        public Color SunColor => _sunColor;
        public float SunIntensity => _sunIntensity;
        public Color AmbientColor => _ambientColor;

        /// <summary>Cấu hình mặc định theo quyết định 2 (dùng cho test và khi chưa gán asset).</summary>
        public static FloorConfig CreateDefault()
        {
            var cfg = CreateInstance<FloorConfig>();
            cfg.name = "FLR_Default (runtime)";
            cfg.SetIdForRuntimeInstance("floor.default");
            return cfg;
        }
    }
}
