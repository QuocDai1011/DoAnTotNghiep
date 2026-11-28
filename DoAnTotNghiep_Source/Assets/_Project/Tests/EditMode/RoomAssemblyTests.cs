using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using NUnit.Framework;
using UnityEditor;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T6: ngân sách đợt quái và dữ liệu phòng mẫu Tầng 1.</summary>
    public class RoomAssemblyTests
    {
        private const string FloorConfigPath = "Assets/_Project/Data/Floors/FLR_Floor1.asset";

        private static FloorConfig Floor1 => AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath);

        [Test]
        public void WaveBudget_NeverExceeded_AndRangedCapped()
        {
            FloorConfig cfg = Floor1;
            for (int seed = 0; seed < 500; seed++)
            {
                List<WaveEntry> wave = WaveBudgetPlanner.PlanWave(new SeededRandom(seed), cfg.Enemies, cfg.WaveBudget,
                    cfg.MaxRangedPerWave, cfg.MaxSupportPerWave);
                int cost = WaveBudgetPlanner.Cost(wave);
                Assert.That(cost, Is.InRange(cfg.WaveBudget - 1, cfg.WaveBudget), $"seed {seed}: dùng gần hết ngân sách");
                int ranged = 0;
                foreach (WaveEntry e in wave) if (e.Enemy.Role == EnemyRole.Ranged) ranged += e.Count;
                Assert.LessOrEqual(ranged, cfg.MaxRangedPerWave, $"seed {seed}");
            }
        }

        [Test]
        public void WaveBudget_SameSeed_SameWave()
        {
            FloorConfig cfg = Floor1;
            string Sig(int s)
            {
                var sb = new System.Text.StringBuilder();
                foreach (WaveEntry e in WaveBudgetPlanner.PlanWave(new SeededRandom(s), cfg.Enemies, 10, 2, 1)) sb.Append(e.Enemy.Id).Append('x').Append(e.Count).Append(';');
                return sb.ToString();
            }
            for (int s = 0; s < 50; s++) Assert.AreEqual(Sig(s), Sig(s));
        }

        [Test]
        public void Floor1_HasTemplateForEveryRoomType()
        {
            FloorConfig cfg = Floor1;
            Assert.IsNotNull(cfg);
            foreach (RoomType type in System.Enum.GetValues(typeof(RoomType)))
            {
                bool found = false;
                foreach (RoomTemplate t in cfg.Templates)
                    if (t != null && t.Type == type && t.Prefab != null && t.Prefab.GetComponent<RoomInstance>() != null) found = true;
                Assert.IsTrue(found, "Thiếu phòng mẫu loại " + type);
            }
        }

        [Test]
        public void Templates_FitInGridCell()
        {
            FloorConfig cfg = Floor1;
            foreach (RoomTemplate t in cfg.Templates)
            {
                Assert.LessOrEqual(t.Size, 24f, t.name + ": GDD tối đa 24 × 24 m");
                // Hai phòng lớn nhất cạnh nhau vẫn còn hành lang ≥ 2 m.
                Assert.GreaterOrEqual(cfg.CellSize - t.Size - 2f, 2f, t.name);
            }
        }

        [Test]
        public void OppositeDoors_AreSymmetric()
        {
            foreach (DoorMask d in new[] { DoorMask.North, DoorMask.East, DoorMask.South, DoorMask.West })
                Assert.AreEqual(d, FloorManager.Opposite(FloorManager.Opposite(d)));
        }
    }
}
