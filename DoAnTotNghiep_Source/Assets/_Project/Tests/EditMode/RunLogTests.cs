using System.IO;
using MushroomHollow.Gameplay.Run;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T10: log CSV mỗi run (đủ cột, thoát dấu phẩy/ngoặc kép, tạo dòng tiêu đề một lần).</summary>
    public class RunLogTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "mh_runlog_" + System.Guid.NewGuid().ToString("N"));
            RunLogger.DirectoryOverride = _dir;
        }

        [TearDown]
        public void TearDown()
        {
            RunLogger.DirectoryOverride = null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static RunSummary Sample(bool victory, string cause = "") => new()
        {
            Victory = victory, ClassId = "class.archer", RunSeed = 123, FloorReached = 1, DurationSeconds = 754.25f,
            Kills = 41, RoomsCleared = 9, DamageDealt = 3120, DamageTaken = 280, GoldEarned = 210,
            SporesEarned = 40, SporesKept = victory ? 40 : 24, Items = 5, Boons = 2, CauseOfDeath = cause, EndedAtUtc = "2026-11-25 10:00:00",
        };

        [Test]
        public void CsvLine_HasOneValuePerColumn()
        {
            string line = RunLogger.ToCsvLine(Sample(true));
            Assert.AreEqual(RunLogger.Columns.Length, line.Split(',').Length);
            StringAssert.Contains("victory", line);
            StringAssert.Contains("754.3", line, "Số thập phân dùng dấu chấm (InvariantCulture)");
        }

        [Test]
        public void CsvLine_EscapesCommasAndQuotes()
        {
            string line = RunLogger.ToCsvLine(Sample(false, "boss, \"Vua\" Slime"));
            StringAssert.EndsWith("\"boss, \"\"Vua\"\" Slime\"", line);
        }

        [Test]
        public void Append_WritesHeaderOnce_ThenOneLinePerRun()
        {
            string path = RunLogger.Append(Sample(true));
            RunLogger.Append(Sample(false, "enemy.slime_mold"));
            Assert.IsTrue(File.Exists(path));
            string[] lines = File.ReadAllLines(path);
            Assert.AreEqual(3, lines.Length, "1 dòng tiêu đề + 2 run");
            Assert.AreEqual(RunLogger.Header, lines[0].TrimStart('﻿'));
            StringAssert.Contains("defeat", lines[2]);
        }
    }
}
