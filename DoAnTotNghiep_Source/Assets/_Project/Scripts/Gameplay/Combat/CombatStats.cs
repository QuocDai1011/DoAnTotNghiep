using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Chỉ số tấn công của nhân vật (GDD mục 4, bảng chỉ số gốc). Từ T7 các giá trị này
    /// được nạp từ ClassDefinition và cộng thêm vật phẩm/nâng cấp; hiện mặc định là Kiếm Sĩ Nấm.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStats : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float _critChance = 0.05f;
        [SerializeField, Min(1f)] private float _critMultiplier = 1.5f;
        [Tooltip("ΣM từ vật phẩm/nâng cấp (0,1 = +10%).")]
        [SerializeField] private float _damageBonus;
        [Tooltip("Tốc đánh (lần/giây). Kiếm Sĩ 1,6 · Cung Thủ 2,5 · Pháp Sư 2,0.")]
        [SerializeField, Min(0.1f)] private float _attacksPerSecond = 1.6f;

        private Health _health;

        public float CritChance { get => _critChance; set => _critChance = Mathf.Clamp01(value); }
        public float CritMultiplier { get => _critMultiplier; set => _critMultiplier = Mathf.Max(1f, value); }
        public float DamageBonus { get => _damageBonus; set => _damageBonus = value; }
        public float AttacksPerSecond { get => _attacksPerSecond; set => _attacksPerSecond = Mathf.Max(0.1f, value); }
        /// <summary>ΣM chỉ cho đòn thường (Đá Mài Nhỏ: +10% mỗi viên).</summary>
        public float PrimaryDamageBonus { get; set; }

        /// <summary>Mẫu sát thương cho đòn thường: cộng thêm <see cref="PrimaryDamageBonus"/>.</summary>
        public DamageInfo CreatePrimaryDamage(float baseDamage, float knockback = 0f, DamageType type = DamageType.Physical)
        {
            DamageInfo d = CreateDamage(baseDamage, knockback, type);
            d.BonusPercent += PrimaryDamageBonus;
            d.Flags |= DamageFlags.Primary;
            return d;
        }
        public Team Team => _health != null ? _health.Team : Team.Player;

        private void Awake() => _health = GetComponent<Health>();

        /// <summary>Tạo mẫu sát thương cho một đòn, đã gieo chí mạng và cộng % tăng sát thương.</summary>
        public DamageInfo CreateDamage(float baseDamage, float knockback = 0f, DamageType type = DamageType.Physical)
        {
            return new DamageInfo
            {
                Source = gameObject,
                SourceTeam = Team,
                BaseDamage = baseDamage,
                BonusPercent = _damageBonus,
                IsCritical = DamageCalculator.RollCritical(CombatRandom.Rng, _critChance),
                CritMultiplier = _critMultiplier,
                Type = type,
                Knockback = knockback,
            };
        }
    }
}
