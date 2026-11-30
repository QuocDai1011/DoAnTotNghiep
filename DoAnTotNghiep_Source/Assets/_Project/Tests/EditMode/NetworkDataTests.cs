using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Network;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T16 – mã phòng co-op (SessionName) và seed chung khi cả nhóm vào hầm ngục.</summary>
    public class NetworkDataTests
    {
        [Test]
        public void Generate_Gives6ValidChars_NoAmbiguousLetters()
        {
            var rng = new System.Random(7);
            for (int i = 0; i < 500; i++)
            {
                string code = RoomCode.Generate(rng);
                Assert.AreEqual(RoomCode.Length, code.Length);
                Assert.IsTrue(RoomCode.IsValid(code), code);
                foreach (char bad in "01OIL") Assert.IsFalse(code.Contains(bad.ToString()), code);
            }
        }

        [Test]
        public void Generate_RarelyRepeats()
        {
            var rng = new System.Random(11);
            var seen = new HashSet<string>();
            for (int i = 0; i < 2000; i++) seen.Add(RoomCode.Generate(rng));
            Assert.GreaterOrEqual(seen.Count, 1998); // 31^6 ≈ 887 triệu mã
        }

        [TestCase("abc234", "ABC234")]
        [TestCase(" ab-c 2_34 ", "ABC234")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void Normalize_UppercasesAndStripsSeparators(string input, string expected) =>
            Assert.AreEqual(expected, RoomCode.Normalize(input));

        [TestCase("ABC234", true)]
        [TestCase("ABC23", false)]
        [TestCase("ABC2345", false)]
        [TestCase("ABC2O4", false)] // chữ O bị loại (dễ nhầm số 0)
        [TestCase("abc234", false)] // phải chuẩn hóa trước
        [TestCase(null, false)]
        public void IsValid(string code, bool expected) => Assert.AreEqual(expected, RoomCode.IsValid(code));

        [Test]
        public void RunLaunch_SeedIsConsumedOnce()
        {
            RunLaunch.PendingSeed = 12345;
            Assert.AreEqual(12345, RunLaunch.ConsumeSeed());
            Assert.AreEqual(0, RunLaunch.ConsumeSeed(), "run sau (chơi lại) phải tự chọn seed mới");
        }

        [Test]
        public void RunLaunch_PendingFloor_ForRejoin_IsConsumedOnce()
        {
            RunLaunch.PendingFloor = 3;
            Assert.AreEqual(3, RunLaunch.ConsumeFloor(), "vào lại giữa run: xuống thẳng tầng của nhóm");
            Assert.AreEqual(0, RunLaunch.ConsumeFloor(), "run sau bắt đầu từ tầng đầu");
        }
    }
}
