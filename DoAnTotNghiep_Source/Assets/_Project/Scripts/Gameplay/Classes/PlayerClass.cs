using System;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Abilities.Archer;
using MushroomHollow.Gameplay.Abilities.Mage;
using MushroomHollow.Gameplay.Abilities.Swordsman;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Player.Attacks;
using MushroomHollow.Gameplay.Stats;
using UnityEngine;

namespace MushroomHollow.Gameplay.Classes
{
    /// <summary>
    /// Nạp một <see cref="ClassDefinition"/> lên nhân vật: chỉ số, năng lượng, đòn thường, 3 kỹ năng, nội tại, model.
    /// Prefab người chơi có sẵn cả 3 component đòn thường; chỉ bật cái của lớp đang chọn.
    /// Thử nghiệm (Editor / Development Build): phím 1 = Kiếm Sĩ, 2 = Cung Thủ, 3 = Pháp Sư.
    /// Chọn lớp thật ở làng/sảnh co-op làm ở T14–T16.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerClass : MonoBehaviour
    {
        [SerializeField] private ClassDefinition _class;
        [Tooltip("Lớp cho phím thử 1/2/3.")]
        [SerializeField] private ClassDefinition[] _debugClasses;
        [SerializeField] private Transform _visualRoot;
#pragma warning disable CS0414 // chỉ dùng trong Editor / Development Build
        [SerializeField] private bool _debugHotkeys = true;
#pragma warning restore CS0414

        private PlayerController _controller;
        private Health _health;
        private CombatStats _stats;
        private PlayerEnergy _energy;
        private AbilityRunner _runner;
        private CharacterAnimator _animator;
        private HitFlash _flash;
        private SwordCombo _sword;
        private BowShooter _bow;
        private FireflyBeam _beam;
        private RootedBodyPassive _rooted;
        private MushroomShield _shield;
        private PlayerStats _playerStats;

        public ClassDefinition Current { get; private set; }
        public event Action<PlayerClass> ClassChanged;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
            _stats = GetComponent<CombatStats>();
            _energy = GetComponent<PlayerEnergy>();
            _runner = GetComponent<AbilityRunner>();
            _animator = GetComponent<CharacterAnimator>();
            _flash = GetComponent<HitFlash>();
            _sword = GetComponent<SwordCombo>();
            _bow = GetComponent<BowShooter>();
            _beam = GetComponent<FireflyBeam>();
            _rooted = GetComponent<RootedBodyPassive>();
            _shield = GetComponent<MushroomShield>();
            _playerStats = GetComponent<PlayerStats>();
            if (_visualRoot == null) _visualRoot = transform.Find("Visual");
        }

        // Start (không phải Awake): AbilityRunner, PlayerEnergy... phải Awake xong mới nạp lớp được.
        private void Start()
        {
            if (Current == null && _class != null) Apply(_class);
        }

        public void Apply(ClassDefinition def)
        {
            if (def == null) return;
            Current = def;
            _runner?.CancelRunning();
            if (TryGetComponent(out Boons.BoonCollection boons)) boons.Clear(); // phước lành gắn với kỹ năng của lớp cũ

            // Chỉ số gốc (vật phẩm cộng thêm qua PlayerStats).
            _health.SetMaxHealth(def.MaxHealth, refill: true);
            _health.Armor = def.Armor;
            _controller.MoveSpeed = def.MoveSpeed;
            _controller.ActionSpeedMultiplier = 1f;
            _controller.MovementLocked = false;
            if (_stats != null)
            {
                _stats.AttacksPerSecond = def.AttacksPerSecond;
                _stats.CritChance = def.CritChance;
                _stats.CritMultiplier = def.CritMultiplier;
            }
            _energy?.Configure(def.Energy, def.MaxEnergy);

            // Đòn thường: bật đúng component của lớp.
            IPrimaryAttack primary = null;
            SetEnabled(_sword, def.Primary == PrimaryAttackKind.SwordCombo);
            SetEnabled(_bow, def.Primary == PrimaryAttackKind.Bow);
            SetEnabled(_beam, def.Primary == PrimaryAttackKind.FireflyBeam);
            switch (def.Primary)
            {
                case PrimaryAttackKind.SwordCombo: if (_sword != null) { _sword.BaseDamage = def.BaseDamage; primary = _sword; } break;
                case PrimaryAttackKind.Bow: if (_bow != null) { _bow.BaseDamage = def.BaseDamage; primary = _bow; } break;
                case PrimaryAttackKind.FireflyBeam: if (_beam != null) { _beam.BaseDamage = def.BaseDamage; primary = _beam; } break;
            }

            // Nội tại + khiên (chỉ Kiếm Sĩ).
            bool swordsman = def.Passive == ClassPassive.RootedBody;
            if (_rooted != null) { _rooted.BaseArmor = def.Armor; _rooted.enabled = swordsman; }
            if (_shield != null) { _shield.Lower(); _shield.Repair(); _shield.enabled = swordsman; }

            if (_runner != null)
            {
                _runner.SetLoadout(primary, def.Secondary, def.Dash, def.Special);
                _runner.Context.BaseDamage = def.BaseDamage;
            }

            if (_playerStats != null)
            {
                _playerStats.SetBase(def.MaxHealth, def.Armor, def.MoveSpeed, def.CritChance);
                _playerStats.Sheet.BaseCritMultiplier = def.CritMultiplier;
                _playerStats.Recompute(refillHealth: true);
            }

            SwapModel(def.ModelPrefab);
            ClassChanged?.Invoke(this);
        }

        private void SwapModel(GameObject modelPrefab)
        {
            if (modelPrefab == null || _visualRoot == null) return;
            for (int i = _visualRoot.childCount - 1; i >= 0; i--)
            {
                GameObject old = _visualRoot.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            GameObject model = Instantiate(modelPrefab, _visualRoot, false);
            model.name = "Model";
            if (_animator != null) _animator.SetAnimator(model.GetComponentInChildren<Animator>());
            _flash?.RefreshRenderers();
            if (_sword != null) _sword.SetTrail(model.GetComponentInChildren<TrailRenderer>(true));
        }

        private static void SetEnabled(Behaviour b, bool on)
        {
            if (b == null) return;
            if (!on && b is IPrimaryAttack p) p.CancelAttack();
            b.enabled = on;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            if (!_debugHotkeys || _debugClasses == null) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) TryDebug(0);
            else if (kb.digit2Key.wasPressedThisFrame) TryDebug(1);
            else if (kb.digit3Key.wasPressedThisFrame) TryDebug(2);
        }

        private void TryDebug(int i)
        {
            if (i < _debugClasses.Length && _debugClasses[i] != null && _debugClasses[i] != Current) Apply(_debugClasses[i]);
        }
#endif
    }
}
