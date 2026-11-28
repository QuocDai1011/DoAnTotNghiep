using System.Collections.Generic;
using System.Diagnostics;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Dungeon;
using NUnit.Framework;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>Test sinh màn (T5): 1.000 seed hợp lệ, cùng seed → cùng tầng, Boss xa nhất, &lt; 500 ms/tầng.</summary>
    public class DungeonGeneratorTests
    {
        private const int SeedCount = 1000;
        private FloorConfig _cfg;

        [SetUp] public void SetUp() => _cfg = FloorConfig.CreateDefault();
        [TearDown] public void TearDown() => Object.DestroyImmediate(_cfg);

        [Test]
        public void ThousandSeeds_AllValid_AndFast()
        {
            var failures = new List<string>();
            int retried = 0;
            double worstMs = 0;
            var total = Stopwatch.StartNew();
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var sw = Stopwatch.StartNew();
                GenerationResult r = DungeonGenerator.Generate(seed, _cfg);
                sw.Stop();
                worstMs = System.Math.Max(worstMs, sw.Elapsed.TotalMilliseconds);
                if (!r.IsValid) failures.Add($"seed {seed}: {string.Join("; ", r.Violations)}");
                if (r.Attempts > 1) retried++;
            }
            total.Stop();
            double avg = total.Elapsed.TotalMilliseconds / SeedCount;
            UnityEngine.Debug.Log($"[DungeonGeneratorTests] {SeedCount} seed: hợp lệ {SeedCount - failures.Count}, sinh lại {retried}, " +
                                  $"trung bình {avg:0.000} ms, chậm nhất {worstMs:0.000} ms");

            Assert.IsEmpty(failures, string.Join("\n", failures));
            Assert.Less(worstMs, 500.0, "Sinh 1 tầng phải dưới 500 ms");
        }

        [Test]
        public void SameSeed_SameGraph()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                string a = DungeonGenerator.Generate(seed * 7919, _cfg).Graph.Signature();
                string b = DungeonGenerator.Generate(seed * 7919, _cfg).Graph.Signature();
                Assert.AreEqual(a, b, $"seed {seed * 7919}");
            }
        }

        [Test]
        public void DifferentSeeds_ProduceVariety()
        {
            var signatures = new HashSet<string>();
            for (int seed = 0; seed < 100; seed++) signatures.Add(DungeonGenerator.Generate(seed, _cfg).Graph.Signature());
            Assert.Greater(signatures.Count, 90, "100 seed phải cho ra gần như 100 tầng khác nhau");
        }

        [Test]
        public void Boss_IsFarthestFromStart_AndEliteBeforeBoss()
        {
            for (int seed = 0; seed < SeedCount; seed++)
            {
                RoomGraph g = DungeonGenerator.Generate(seed, _cfg).Graph;
                RoomNode boss = g.Boss;
                Assert.AreEqual(RoomType.Boss, boss.Type);
                foreach (RoomNode r in g.Rooms)
                    if (r != boss) Assert.Less(r.Depth, boss.Depth, $"seed {seed}: {r} không được xa bằng Boss");

                RoomNode elite = null;
                foreach (RoomNode r in g.Rooms) if (r.Type == RoomType.Elite) elite = r;
                Assert.IsNotNull(elite, $"seed {seed}");
                Assert.IsTrue(elite.IsMainPath);
                Assert.That(boss.MainIndex - elite.MainIndex, Is.InRange(1, 2), $"seed {seed}");
            }
        }

        [Test]
        public void Layout_MatchesDecision2()
        {
            for (int seed = 0; seed < SeedCount; seed++)
            {
                RoomGraph g = DungeonGenerator.Generate(seed, _cfg).Graph;
                Assert.That(g.Count, Is.InRange(10, 12), $"seed {seed}");
                Assert.That(g.MainPath.Count, Is.InRange(6, 7), $"seed {seed}");
                Assert.AreEqual(3, g.Branches.Count, $"seed {seed}");
                int shops = 0;
                foreach (RoomNode r in g.Rooms) if (r.Type == RoomType.Shop) shops++;
                Assert.AreEqual(1, shops, $"seed {seed}");
                Assert.AreEqual(g.Count - 1, g.EdgeCount, $"seed {seed}: phải là cây");
            }
        }

        [Test]
        public void DoorMasks_MatchConnections()
        {
            RoomGraph g = DungeonGenerator.Generate(42, _cfg).Graph;
            foreach (RoomNode r in g.Rooms)
            {
                DoorMask expected = DoorMask.None;
                foreach (RoomNode n in r.Neighbors) expected |= RoomGraph.DoorTowards(r.Cell, n.Cell);
                Assert.AreEqual(expected, r.Doors, r.ToString());
                Assert.AreNotEqual(DoorMask.None, r.Doors);
            }
        }

        [Test]
        public void Validator_DetectsBrokenGraph()
        {
            RoomGraph g = DungeonGenerator.GenerateOnce(1, _cfg);
            g.Boss.Type = RoomType.Combat; // phá ràng buộc: không còn Boss
            var v = new List<string>();
            DungeonGenerator.Validate(g, _cfg, v);
            Assert.IsNotEmpty(v);
        }

        [Test]
        public void RunContext_SubSeedsAreStableAndIndependent()
        {
            var a = new RunContext(777);
            var b = new RunContext(777);
            Assert.AreEqual(a.FloorSeed(1), b.FloorSeed(1));
            Assert.AreNotEqual(a.FloorSeed(1), a.FloorSeed(2));
            Assert.AreNotEqual(a.SpawnSeed(1, 3), a.LootSeed(1, 3));
            Assert.AreNotEqual(a.SpawnSeed(1, 3), a.SpawnSeed(2, 3));
            Assert.AreNotEqual(new RunContext(778).FloorSeed(1), a.FloorSeed(1));
        }
    }
}
