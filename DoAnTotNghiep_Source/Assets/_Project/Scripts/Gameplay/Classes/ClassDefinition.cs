using MushroomHollow.Data;
using MushroomHollow.Gameplay.Abilities;
using UnityEngine;

namespace MushroomHollow.Gameplay.Classes
{
    public enum PrimaryAttackKind : byte
    {
        SwordCombo = 0,
        Bow = 1,
        FireflyBeam = 2,
    }

    public enum ClassPassive : byte
    {
        RootedBody = 0, // Thân Rễ (Kiếm Sĩ)
        HawkEye = 1,    // Mắt Diều Hâu (Cung Thủ)
        Glimmer = 2,    // Ánh Le Lói (Pháp Sư): cứu đồng đội nhanh gấp đôi, dùng ở T18
    }

    /// <summary>
    /// Lớp nhân vật (GDD mục 4, TDD mục 8): chỉ số gốc + đòn thường + 3 kỹ năng + nội tại + model.
    /// Nằm ở tầng Gameplay (không phải Data) vì tham chiếu AbilityDefinition.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Class Definition", fileName = "CLS_New")]
    public sealed class ClassDefinition : DefinitionBase
    {
        [SerializeField] private string _nameKey;
        [SerializeField] private string _displayName;

        [Header("Chỉ số gốc")]
        [SerializeField, Min(1)] private int _maxHealth = 140;
        [SerializeField, Range(0f, 0.75f)] private float _armor = 0.15f;
        [SerializeField, Min(0f)] private float _moveSpeed = 5f;
        [SerializeField, Min(0f)] private float _baseDamage = 18f;
        [SerializeField, Min(0.1f)] private float _attacksPerSecond = 1.6f;
        [SerializeField, Range(0f, 1f)] private float _critChance = 0.05f;
        [SerializeField, Min(1f)] private float _critMultiplier = 1.5f;

        [Header("Năng lượng")]
        [SerializeField] private EnergyType _energy = EnergyType.Rage;
        [SerializeField, Min(1f)] private float _maxEnergy = 100f;

        [Header("Hành động")]
        [SerializeField] private PrimaryAttackKind _primary;
        [SerializeField] private AbilityDefinition _secondary;
        [SerializeField] private AbilityDefinition _dash;
        [SerializeField] private AbilityDefinition _special;
        [SerializeField] private ClassPassive _passive;

        [Header("Hình ảnh")]
        [Tooltip("Model có Animator (rig Medium), vũ khí gắn sẵn.")]
        [SerializeField] private GameObject _modelPrefab;

        public string NameKey => _nameKey;
        public string DisplayName => _displayName;
        public int MaxHealth => _maxHealth;
        public float Armor => _armor;
        public float MoveSpeed => _moveSpeed;
        public float BaseDamage => _baseDamage;
        public float AttacksPerSecond => _attacksPerSecond;
        public float CritChance => _critChance;
        public float CritMultiplier => _critMultiplier;
        public EnergyType Energy => _energy;
        public float MaxEnergy => _maxEnergy;
        public PrimaryAttackKind Primary => _primary;
        public AbilityDefinition Secondary => _secondary;
        public AbilityDefinition Dash => _dash;
        public AbilityDefinition Special => _special;
        public ClassPassive Passive => _passive;
        public GameObject ModelPrefab => _modelPrefab;
    }
}
