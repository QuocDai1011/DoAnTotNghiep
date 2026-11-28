using UnityEngine;

namespace MushroomHollow.Data
{
    /// <summary>Vai trò của quái (GDD mục 5). Dùng để giới hạn số quái Ranged/Support mỗi đợt.</summary>
    public enum EnemyRole : byte
    {
        Rusher = 0,
        Ranged = 1,
        Tank = 2,
        Support = 3,
        Boss = 4,
    }

    /// <summary>Kiểu "não": quái thường dùng FSM, boss dùng Behavior Tree (TDD mục 5).</summary>
    public enum BrainType : byte
    {
        StateMachine = 0,
        BehaviorTree = 1,
    }

    /// <summary>
    /// Chỉ số thiết kế của một loại quái (TDD mục 8). Prefab chỉ chứa hình ảnh + component;
    /// mọi con số cân bằng nằm ở đây để chỉnh trong Inspector mà không sửa prefab.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Enemy Definition", fileName = "ENM_New")]
    public sealed class EnemyDefinition : DefinitionBase
    {
        [Header("Hiển thị")]
        [Tooltip("Khóa localization của tên quái.")]
        [SerializeField] private string _nameKey;
        [SerializeField] private GameObject _prefab;

        [Header("Vai trò")]
        [SerializeField] private EnemyRole _role;
        [SerializeField] private BrainType _brain = BrainType.StateMachine;
        [Tooltip("Giá trong ngân sách độ khó của đợt (GDD mục 6: Slime 2, Nấm Phun 3, Bọ Cánh Cứng 5).")]
        [SerializeField, Min(0)] private int _budgetCost = 2;
        [Tooltip("Số con xuất hiện cùng lúc mỗi lần được chọn (Dơi Đêm: nhóm 3). Giá trong ngân sách tính cho cả nhóm.")]
        [SerializeField, Min(1)] private int _groupSize = 1;

        [Header("Chỉ số")]
        [SerializeField, Min(1)] private int _maxHealth = 30;
        [SerializeField, Range(0f, 0.75f)] private float _armor;
        [Tooltip("Sát thương đòn đặc trưng.")]
        [SerializeField, Min(0f)] private float _damage = 8f;
        [SerializeField, Min(0f)] private float _moveSpeed = 3.5f;
        [SerializeField, Range(0f, 1f)] private float _knockbackResistance;

        [Header("AI")]
        [Tooltip("Bán kính phát hiện người chơi (TDD: 8–12 m).")]
        [SerializeField, Min(1f)] private float _detectionRadius = 10f;
        [Tooltip("Bắt đầu ra đòn khi mục tiêu ở trong khoảng này.")]
        [SerializeField, Min(0.1f)] private float _attackRange = 3f;
        [Tooltip("Quái bắn xa: khoảng cách muốn giữ. Gần hơn mức này sẽ lùi giãn cách. 0 = không lùi.")]
        [SerializeField, Min(0f)] private float _preferredRange;
        [SerializeField, Min(0f)] private float _attackCooldown = 1.2f;

        [Header("Phần thưởng")]
        [SerializeField] private Vector2Int _goldDrop = new(1, 5);

        public string NameKey => _nameKey;
        public GameObject Prefab => _prefab;
        public EnemyRole Role => _role;
        public BrainType Brain => _brain;
        public int BudgetCost => _budgetCost;
        public int GroupSize => Mathf.Max(1, _groupSize);
        public int MaxHealth => _maxHealth;
        public float Armor => _armor;
        public float Damage => _damage;
        public float MoveSpeed => _moveSpeed;
        public float KnockbackResistance => _knockbackResistance;
        public float DetectionRadius => _detectionRadius;
        public float AttackRange => _attackRange;
        public float PreferredRange => _preferredRange;
        public float AttackCooldown => _attackCooldown;
        public Vector2Int GoldDrop => _goldDrop;
        /// <summary>Đánh gần (giữ "vé" tấn công, lao vào mục tiêu). Ranged và Support đứng xa.</summary>
        public bool IsMelee => _role == EnemyRole.Rusher || _role == EnemyRole.Tank;
    }
}
