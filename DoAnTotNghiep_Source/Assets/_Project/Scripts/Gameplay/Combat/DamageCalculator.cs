using System;
using MushroomHollow.Core;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Công thức sát thương duy nhất của game (TDD mục 4):
    ///
    ///     D = ⌊ B · (1 + ΣM) · C · (1 − A) · (1 − R) ⌋,  D ≥ 1
    ///
    /// B: sát thương gốc · ΣM: tổng % tăng (cộng dồn) · C: hệ số chí mạng (1 nếu không chí mạng)
    /// A: giáp mục tiêu (tối đa 75%) · R: giảm sát thương từ khiên/hướng đánh (lấy lớn nhất).
    /// Hàm thuần, không phụ thuộc MonoBehaviour, chạy được trên máy nào cũng cho cùng kết quả.
    /// </summary>
    public static class DamageCalculator
    {
        public const float MaxArmor = 0.75f;

        // Bù sai số số thực để 18 × 0,85 = 15,3 không thành 15,2999 rồi làm tròn xuống sai.
        private const float FloorEpsilon = 1e-4f;

        public static int Compute(float baseDamage, float bonusPercent, float critMultiplier, float armor, float reduction)
        {
            if (baseDamage <= 0f) return 0;

            float m = Math.Max(0f, 1f + bonusPercent);
            float c = Math.Max(1f, critMultiplier);
            float a = Math.Clamp(armor, 0f, MaxArmor);
            float r = Math.Clamp(reduction, 0f, 1f);

            float raw = baseDamage * m * c * (1f - a) * (1f - r);
            int damage = (int)Math.Floor(raw + FloorEpsilon);
            return Math.Max(1, damage);
        }

        public static int Compute(in DamageInfo info, float targetArmor, float reduction)
        {
            float armor = info.Has(DamageFlags.IgnoreArmor) || info.Type == DamageType.True ? 0f : targetArmor;
            float crit = info.IsCritical ? info.CritMultiplier : 1f;
            return Compute(info.BaseDamage, info.BonusPercent, crit, armor, reduction);
        }

        /// <summary>Gieo chí mạng bằng bộ sinh số có seed (cấm UnityEngine.Random trong logic gameplay).</summary>
        public static bool RollCritical(SeededRandom rng, float critChance) => critChance > 0f && rng.Value < critChance;
    }
}
