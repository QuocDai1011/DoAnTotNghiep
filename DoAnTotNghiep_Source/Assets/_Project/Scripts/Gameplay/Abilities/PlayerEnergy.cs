using System;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities
{
    public enum EnergyType : byte
    {
        Rage = 0,  // Nộ (Kiếm Sĩ)
        Focus = 1, // Tập Trung (Cung Thủ)
        Mana = 2,  // Mana (Pháp Sư)
    }

    /// <summary>
    /// Năng lượng của lớp (GDD mục 4), tối đa 100. Luật tích đã chốt cho T7 ("đầy sau ~1 phòng"):
    /// - Nộ: +5 mỗi nhát chém trúng (1 lần/nhát), +1 mỗi 2 máu bị mất; không đánh/bị đánh 5 s thì giảm 5/s.
    /// - Tập Trung: +4 mỗi mũi trúng, từ mũi thứ 3 liên tiếp +8; bắn trượt thì mất chuỗi (giữ điểm).
    /// - Mana: tự hồi 8/s.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerEnergy : MonoBehaviour
    {
        [SerializeField] private EnergyType _type = EnergyType.Rage;
        [SerializeField, Min(1f)] private float _max = 100f;
        [Header("Nộ")]
        [SerializeField] private float _ragePerHit = 5f;
        [SerializeField] private float _ragePerDamageTaken = 0.5f;
        [SerializeField] private float _rageDecayDelay = 5f;
        [SerializeField] private float _rageDecayPerSecond = 5f;
        [Header("Tập Trung")]
        [SerializeField] private float _focusPerHit = 4f;
        [SerializeField] private float _focusPerStreakHit = 8f;
        [SerializeField, Min(1)] private int _streakThreshold = 3;
        [Header("Mana")]
        [SerializeField] private float _manaRegenPerSecond = 8f;

        private Health _health;
        private float _lastCombatTime = -100f;

        public EnergyType Type => _type;
        public float Current { get; private set; }
        public float Max => _max;
        public float Normalized => Current / _max;
        public int Streak { get; private set; }

        public event Action<PlayerEnergy> Changed;

        private void Awake() => _health = GetComponent<Health>();

        private void OnEnable() { if (_health != null) _health.Damaged += OnDamaged; }
        private void OnDisable() { if (_health != null) _health.Damaged -= OnDamaged; }

        /// <summary>Đổi loại năng lượng khi đổi lớp. Mana bắt đầu đầy, Nộ/Tập Trung bắt đầu từ 0.</summary>
        public void Configure(EnergyType type, float max)
        {
            _type = type;
            _max = Mathf.Max(1f, max);
            Streak = 0;
            Set(type == EnergyType.Mana ? _max : 0f);
        }

        public bool Has(float amount) => Current + 0.001f >= amount;

        public bool TrySpend(float amount)
        {
            if (amount <= 0f) return true;
            if (!Has(amount)) return false;
            Set(Current - amount);
            return true;
        }

        /// <summary>Hệ số năng lượng nhận được (vật phẩm Hạt Năng Lượng). Chỉ nhân phần tăng từ đánh/nhận đòn/hồi mana.</summary>
        public float GainMultiplier { get; set; } = 1f;

        public void Add(float amount)
        {
            if (amount != 0f) Set(Current + amount);
        }

        /// <summary>Đòn thường trúng (Kiếm Sĩ: gọi 1 lần mỗi nhát; Cung Thủ: mỗi mũi tên).</summary>
        public void ReportPrimaryHit()
        {
            _lastCombatTime = Time.time;
            switch (_type)
            {
                case EnergyType.Rage:
                    Add(_ragePerHit * GainMultiplier);
                    break;
                case EnergyType.Focus:
                    Streak++;
                    Add((Streak >= _streakThreshold ? _focusPerStreakHit : _focusPerHit) * GainMultiplier);
                    break;
            }
        }

        /// <summary>Mũi tên bay hết tầm mà không trúng ai: mất chuỗi Tập Trung.</summary>
        public void ReportPrimaryMiss()
        {
            if (_type == EnergyType.Focus) Streak = 0;
        }

        private void OnDamaged(Health h, in DamageInfo info, in DamageResult result)
        {
            if (result.Amount <= 0) return;
            _lastCombatTime = Time.time;
            if (_type == EnergyType.Rage) Add(result.Amount * _ragePerDamageTaken * GainMultiplier);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            switch (_type)
            {
                case EnergyType.Mana:
                    if (Current < _max) Add(_manaRegenPerSecond * GainMultiplier * dt);
                    break;
                case EnergyType.Rage:
                    if (Current > 0f && Time.time - _lastCombatTime > _rageDecayDelay) Add(-_rageDecayPerSecond * dt);
                    break;
            }
        }

        private void Set(float value)
        {
            float v = Mathf.Clamp(value, 0f, _max);
            if (Mathf.Approximately(v, Current)) { Current = v; return; }
            Current = v;
            Changed?.Invoke(this);
        }
    }
}
