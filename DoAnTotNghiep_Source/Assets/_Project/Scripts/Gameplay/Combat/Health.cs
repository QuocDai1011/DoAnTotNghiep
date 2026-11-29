using System.Collections.Generic;
using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    public delegate void DamagedHandler(Health health, in DamageInfo info, in DamageResult result);

    /// <summary>
    /// Máu của người chơi và quái (dùng chung, TDD mục 2 nguyên tắc 2).
    /// <see cref="ApplyDamage"/> tính sát thương bằng <see cref="DamageCalculator"/>, trừ máu,
    /// rồi phát <see cref="HealthDamaged"/> / <see cref="HealthDied"/> lên EventBus.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour, IPoolable
    {
        [SerializeField, Min(1)] private int _maxHealth = 100;
        [Tooltip("A: giáp, giảm sát thương theo %. Tối đa 75%.")]
        [SerializeField, Range(0f, DamageCalculator.MaxArmor)] private float _armor;
        [SerializeField] private Team _team = Team.Enemy;

        private readonly List<IDamageReducer> _reducers = new();
        private Invulnerability _invulnerability;
        private int _current;
        private bool _initialized;
        private int _shield;
        private float _shieldUntil;

        /// <summary>Sự kiện cục bộ cho component cùng object (nháy trắng, nộ của Kiếm Sĩ...).</summary>
        public event DamagedHandler Damaged;
        public event System.Action<Health> Died;
        public event System.Action<Health, int> Healed;
        /// <summary>Sống lại sau khi chết (hồi sinh, hình nộm đứng dậy, lấy lại từ pool).</summary>
        public event System.Action<Health> Revived;
        /// <summary>Một đòn bị chặn hoàn toàn bởi bộ giảm 100% (khiên đỡ đúng lúc).</summary>
        public event System.Action<Health, DamageInfo> Parried;
        /// <summary>Khiên hấp thụ thay đổi (nhận khiên, khiên bị đánh vỡ, hết hạn khi bị đánh).</summary>
        public event System.Action<Health> ShieldChanged;

        public int Max => _maxHealth;
        public int Current { get { EnsureInitialized(); return _current; } }
        public float Normalized => (float)Current / _maxHealth;
        public bool IsDead { get; private set; }
        /// <summary>Lượng sát thương khiên hấp thụ còn chặn được (khiên pha lê của Pháp Sư Pha Lê). 0 khi đã hết hạn.</summary>
        public int Shield => _shield > 0 && Time.time < _shieldUntil ? _shield : 0;
        public Team Team
        {
            get => _team;
            set
            {
                if (_team == value) return;
                _team = value;
                if (isActiveAndEnabled) { CombatRegistry.Unregister(this); CombatRegistry.Register(this); }
            }
        }
        public float Armor { get => _armor; set => _armor = Mathf.Clamp(value, 0f, DamageCalculator.MaxArmor); }

        private void Awake()
        {
            _invulnerability = GetComponent<Invulnerability>();
            EnsureInitialized();
        }

        private void OnEnable() => CombatRegistry.Register(this);
        private void OnDisable() => CombatRegistry.Unregister(this);

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _current = _maxHealth;
        }

        /// <summary>
        /// Bản sao nhân vật của người chơi máy khác (co-op T17): máu chép từ mạng, sát thương lên nó được
        /// <see cref="NetGate"/> chuyển cho máy chủ nhân vật thay vì trừ tại chỗ.
        /// </summary>
        public bool IsProxy { get; set; }

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (NetGate.Current != null && NetGate.Current.InterceptDamage(this, info, out DamageResult routed)) return routed;
            return ApplyDamageCore(info, predicted: false);
        }

        /// <summary>Áp sát thương bỏ qua cổng mạng (mạng gọi khi nhận sát thương đã được Master/chủ nhân vật xác nhận).</summary>
        public DamageResult ApplyDamageAuthoritative(in DamageInfo info) => ApplyDamageCore(info, predicted: false);

        /// <summary>
        /// Sát thương "dự đoán" lên quái ở máy không phải Master: phát đủ hiệu ứng trúng đòn (số sát thương, nháy, hút máu...)
        /// và trừ máu tạm, nhưng không bao giờ hạ gục – Master quyết định, ảnh chụp phòng ghi đè máu sau.
        /// </summary>
        public DamageResult ApplyPredicted(in DamageInfo info) => ApplyDamageCore(info, predicted: true);

        /// <summary>Đặt máu theo trạng thái mạng (không phát sự kiện).</summary>
        public void SetNetworkHealth(int current, int max)
        {
            EnsureInitialized();
            if (max > 0) _maxHealth = max;
            _current = Mathf.Clamp(current, IsDead ? 0 : 1, _maxHealth);
        }

        /// <summary>Hạ gục theo lệnh mạng (Master báo quái chết / chủ nhân vật báo đã gục).</summary>
        public void NetworkKill(GameObject killer)
        {
            EnsureInitialized();
            if (IsDead) return;
            _current = 0;
            IsDead = true;
            Died?.Invoke(this);
            EventBus.Publish(new HealthDied(this, killer));
        }

        private DamageResult ApplyDamageCore(in DamageInfo info, bool predicted)
        {
            EnsureInitialized();
            if (IsDead || info.BaseDamage <= 0f) return new DamageResult { Blocked = true, RemainingHealth = _current };

            if (!info.Has(DamageFlags.IgnoreInvulnerability) && _invulnerability != null && _invulnerability.IsInvulnerable)
                return new DamageResult { Blocked = true, RemainingHealth = _current };

            float reduction = 0f;
            for (int i = 0; i < _reducers.Count; i++) reduction = Mathf.Max(reduction, _reducers[i].GetReduction(info));

            // Giảm 100% (đỡ đúng lúc): chặn hẳn, không áp dụng quy tắc "sát thương tối thiểu 1".
            if (reduction >= 0.999f)
            {
                var parried = new DamageResult { Blocked = true, Parried = true, RemainingHealth = _current };
                Parried?.Invoke(this, info);
                return parried;
            }

            int amount = DamageCalculator.Compute(info, _armor, reduction);
            int absorbed = 0;
            if (Shield > 0)
            {
                // Khiên hấp thụ trước, phần dư mới trừ vào máu.
                absorbed = Mathf.Min(_shield, amount);
                _shield -= absorbed;
                amount -= absorbed;
                ShieldChanged?.Invoke(this);
            }
            _current = Mathf.Max(predicted ? 1 : 0, _current - amount);
            bool killed = _current == 0;
            if (killed) IsDead = true;

            var result = new DamageResult
            {
                Amount = amount,
                Absorbed = absorbed,
                RemainingHealth = _current,
                Killed = killed,
                IsCritical = info.IsCritical,
            };

            Damaged?.Invoke(this, info, result);
            EventBus.Publish(new HealthDamaged(this, info, result));

            if (killed)
            {
                Died?.Invoke(this);
                EventBus.Publish(new HealthDied(this, info.Source));
            }
            return result;
        }

        /// <summary>Hồi máu, không vượt tối đa. Trả về lượng thực sự hồi được.</summary>
        public int Heal(int amount)
        {
            EnsureInitialized();
            if (IsDead || amount <= 0) return 0;
            int healed = Mathf.Min(amount, _maxHealth - _current);
            if (healed <= 0) return 0;
            _current += healed;
            Healed?.Invoke(this, healed);
            EventBus.Publish(new HealthHealed(this, healed));
            return healed;
        }

        /// <summary>
        /// Nhận khiên hấp thụ <paramref name="amount"/> sát thương trong <paramref name="duration"/> giây.
        /// Không cộng dồn: lấy giá trị lớn hơn và làm mới thời gian.
        /// </summary>
        public void AddShield(int amount, float duration)
        {
            if (IsDead || amount <= 0 || duration <= 0f) return;
            _shield = Mathf.Max(Shield, amount);
            _shieldUntil = Time.time + duration;
            ShieldChanged?.Invoke(this);
        }

        public void ClearShield()
        {
            if (_shield == 0) return;
            _shield = 0;
            ShieldChanged?.Invoke(this);
        }

        /// <summary>Đặt lại đầy máu, sống lại (pool, hồi sinh).</summary>
        public void ResetHealth()
        {
            _shield = 0;
            bool wasDead = IsDead;
            _initialized = true;
            _current = _maxHealth;
            IsDead = false;
            if (wasDead) Revived?.Invoke(this);
        }

        /// <summary>Hồi sinh với <paramref name="fraction"/> máu tối đa (Trái Tim Thứ Hai: 50%).</summary>
        public void Revive(float fraction)
        {
            ResetHealth();
            _current = Mathf.Clamp(Mathf.RoundToInt(_maxHealth * fraction), 1, _maxHealth);
        }

        public void SetMaxHealth(int max, bool refill)
        {
            EnsureInitialized();
            _maxHealth = Mathf.Max(1, max);
            _current = refill ? _maxHealth : Mathf.Min(_current, _maxHealth);
        }

        public void AddReducer(IDamageReducer reducer)
        {
            if (reducer != null && !_reducers.Contains(reducer)) _reducers.Add(reducer);
        }

        public void RemoveReducer(IDamageReducer reducer) => _reducers.Remove(reducer);

        void IPoolable.OnSpawned() => ResetHealth();
        void IPoolable.OnDespawned() { }
    }
}
