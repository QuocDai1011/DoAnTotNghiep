using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>Kiểm tra công thức D = ⌊B·(1+ΣM)·C·(1−A)·(1−R)⌋, D ≥ 1 (TDD mục 4 và mục 10).</summary>
    public class DamageCalculatorTests
    {
        [Test]
        public void BasicHit_AppliesArmor()
        {
            // Kiếm Sĩ đánh 18 vào mục tiêu giáp 15%: 18 × 0,85 = 15,3 → 15
            Assert.AreEqual(15, DamageCalculator.Compute(18f, 0f, 1f, 0.15f, 0f));
        }

        [Test]
        public void Armor_IsCappedAt75Percent()
        {
            Assert.AreEqual(25, DamageCalculator.Compute(100f, 0f, 1f, 0.9f, 0f));
            Assert.AreEqual(25, DamageCalculator.Compute(100f, 0f, 1f, 0.75f, 0f));
        }

        [Test]
        public void MinimumDamage_IsOne()
        {
            Assert.AreEqual(1, DamageCalculator.Compute(1f, 0f, 1f, 0.75f, 0f));
            Assert.AreEqual(1, DamageCalculator.Compute(5f, 0f, 1f, 0f, 1f)); // chặn 100% vẫn mất 1
        }

        [Test]
        public void ZeroOrNegativeBase_DealsNothing()
        {
            Assert.AreEqual(0, DamageCalculator.Compute(0f, 0.5f, 2f, 0f, 0f));
            Assert.AreEqual(0, DamageCalculator.Compute(-5f, 0f, 1f, 0f, 0f));
        }

        [Test]
        public void Critical_MultipliesCorrectly()
        {
            Assert.AreEqual(15, DamageCalculator.Compute(10f, 0f, 1.5f, 0f, 0f));
            Assert.AreEqual(24, DamageCalculator.Compute(12f, 0f, 2f, 0f, 0f)); // Cung Thủ ×2
        }

        [Test]
        public void BonusPercents_AreAdditive()
        {
            // Mắt Diều Hâu +25% và Đá Mài +10% cộng chung: 10 × 1,35 = 13,5 → 13 (không phải 10 × 1,25 × 1,1 = 13,75)
            Assert.AreEqual(13, DamageCalculator.Compute(10f, 0.25f + 0.10f, 1f, 0f, 0f));
        }

        [Test]
        public void NegativeBonus_ClampsAtZeroMultiplier_ButStillMinimumOne()
        {
            Assert.AreEqual(1, DamageCalculator.Compute(50f, -2f, 1f, 0f, 0f));
        }

        [Test]
        public void Reduction_Applies()
        {
            // Khiên Mũ Nấm chặn 70%
            Assert.AreEqual(30, DamageCalculator.Compute(100f, 0f, 1f, 0f, 0.7f));
        }

        [Test]
        public void FullFormula_AllTerms()
        {
            // 40 × 1,2 × 1,5 × 0,9 × 0,7 = 45,36 → 45
            Assert.AreEqual(45, DamageCalculator.Compute(40f, 0.2f, 1.5f, 0.1f, 0.3f));
        }

        [Test]
        public void DamageInfo_TrueDamageAndIgnoreArmor_SkipArmor()
        {
            var info = DamageInfo.Simple(20f);
            Assert.AreEqual(10, DamageCalculator.Compute(info, 0.5f, 0f));
            info.Type = DamageType.True;
            Assert.AreEqual(20, DamageCalculator.Compute(info, 0.5f, 0f));
            info.Type = DamageType.Physical;
            info.Flags = DamageFlags.IgnoreArmor;
            Assert.AreEqual(20, DamageCalculator.Compute(info, 0.5f, 0f));
        }

        [Test]
        public void DamageInfo_CritMultiplierOnlyWhenCritical()
        {
            var info = DamageInfo.Simple(10f);
            info.CritMultiplier = 2f;
            Assert.AreEqual(10, DamageCalculator.Compute(info, 0f, 0f));
            info.IsCritical = true;
            Assert.AreEqual(20, DamageCalculator.Compute(info, 0f, 0f));
        }

        [Test]
        public void RollCritical_MatchesChanceRoughly()
        {
            var rng = new SeededRandom(77);
            int crits = 0;
            for (int i = 0; i < 20000; i++) if (DamageCalculator.RollCritical(rng, 0.1f)) crits++;
            Assert.That(crits, Is.InRange(1800, 2200));
            Assert.IsFalse(DamageCalculator.RollCritical(rng, 0f));
        }
    }
}
