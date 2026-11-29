using System.Linq;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Hazards;
using MushroomHollow.Gameplay.Interaction;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T12 – Tầng 2 Hang Pha Lê: dữ liệu tầng, phòng mẫu, quái, khiên hấp thụ, nhóm Dơi, hình nón báo trước.</summary>
    public class Floor2DataTests
    {
        private const string Floor2 = "Assets/_Project/Data/Floors/FLR_Floor2.asset";
        private static FloorConfig Cfg => AssetDatabase.LoadAssetAtPath<FloorConfig>(Floor2);
        private static EnemyDefinition Def(string file) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/" + file + ".asset");

        [Test]
        public void FloorConfig_HasThemeEnemiesAndScaling()
        {
            FloorConfig cfg = Cfg;
            Assert.IsNotNull(cfg, "Thiếu FLR_Floor2");
            Assert.AreEqual("Hang Pha Lê", cfg.DisplayName);
            Assert.AreEqual(1.6f, cfg.EnemyHealthMultiplier, 0.001f, "GDD: máu quái Tầng 2 ×1,6");
            Assert.AreEqual(1.3f, cfg.EnemyDamageMultiplier, 0.001f, "GDD: sát thương quái Tầng 2 ×1,3");
            CollectionAssert.AreEquivalent(new[] { "enemy.bat", "enemy.crystal_mage", "enemy.golem" }, cfg.Enemies.Select(e => e.Id).ToArray());
            Assert.IsTrue(cfg.OverrideLighting);
            Assert.IsNotNull(cfg.CorridorFloor);
        }

        [Test]
        public void RoomTemplates_About14_CoverEveryRoomType()
        {
            RoomTemplate[] t = Cfg.Templates;
            Assert.That(t.Length, Is.InRange(14, 16), "GDD: khoảng 14 mẫu mỗi tầng");
            Assert.AreEqual(1, t.Count(x => x.Type == RoomType.Start));
            Assert.GreaterOrEqual(t.Count(x => x.Type == RoomType.Combat && x.Size <= 12f), 4, "4 phòng chiến đấu nhỏ");
            Assert.GreaterOrEqual(t.Count(x => x.Type == RoomType.Combat && x.Size >= 20f), 4, "4 phòng chiến đấu lớn");
            Assert.GreaterOrEqual(t.Count(x => x.Type == RoomType.Elite), 2);
            foreach (RoomType type in new[] { RoomType.Boss, RoomType.Chest, RoomType.Shop, RoomType.Spring, RoomType.Event })
                Assert.AreEqual(1, t.Count(x => x.Type == type), type.ToString());
            foreach (RoomTemplate x in t)
            {
                Assert.IsNotNull(x.Prefab, x.Id);
                StringAssert.StartsWith("room.f2.", x.Id);
                var room = x.Prefab.GetComponent<RoomInstance>();
                Assert.IsNotNull(room, x.Id);
                Assert.AreEqual(4, room.Sockets.Count, x.Id + ": đủ 4 khe cửa");
            }
        }

        [Test]
        public void SpecialRooms_HaveContent()
        {
            RoomTemplate[] t = Cfg.Templates;
            RoomTemplate boss = t.Single(x => x.Type == RoomType.Boss);
            Assert.IsFalse(boss.HasEnemies, "Phòng boss: trận boss thay cho đợt quái");
            var enc = boss.Prefab.GetComponentInChildren<BossEncounter>(true);
            Assert.IsNotNull(enc);
            var prefab = (GameObject)new SerializedObject(enc).FindProperty("_bossPrefab").objectReferenceValue;
            Assert.IsNotNull(prefab.GetComponent<CrystalSpiderBoss>(), "Boss Tầng 2 là Nhện Pha Lê");
            Assert.IsNotNull(boss.Prefab.GetComponentInChildren<ExitPortal>(true), "Phòng boss có cổng");
            Assert.IsNotNull(t.Single(x => x.Type == RoomType.Shop).Prefab.GetComponentInChildren<ShopKeeper>(true));
            Assert.IsNotNull(t.Single(x => x.Type == RoomType.Spring).Prefab.GetComponentInChildren<SpringFountain>(true));
            // Mối nguy có mặt trong các phòng chiến đấu.
            Assert.GreaterOrEqual(t.Count(x => x.Prefab.GetComponentInChildren<ExplodingCrystal>(true) != null), 5, "Pha lê nổ");
            Assert.GreaterOrEqual(t.Count(x => x.Prefab.GetComponentInChildren<SlipperyZone>(true) != null), 4, "Sàn trơn");
        }

        [Test]
        public void Enemies_StatsFollowGdd()
        {
            EnemyDefinition bat = Def("ENM_Bat"), mage = Def("ENM_CrystalMage"), golem = Def("ENM_Golem");
            Assert.AreEqual((35, 9f, EnemyRole.Rusher, 3), (bat.MaxHealth, bat.Damage, bat.Role, bat.GroupSize));
            Assert.AreEqual((60, 6f, EnemyRole.Support), (mage.MaxHealth, mage.Damage, mage.Role));
            Assert.AreEqual((140, 18f, EnemyRole.Tank), (golem.MaxHealth, golem.Damage, golem.Role));
            Assert.IsFalse(mage.IsMelee, "Support đứng xa, không giành vé tấn công cận chiến");
            Assert.IsTrue(bat.IsMelee && golem.IsMelee);
            foreach (EnemyDefinition d in new[] { bat, mage, golem }) Assert.IsNotNull(d.Prefab, d.Id);
        }

        [Test]
        public void Planner_BatsSpawnInGroupsOfThree_WithinBudget()
        {
            EnemyDefinition bat = Def("ENM_Bat");
            var pool = new[] { bat, Def("ENM_CrystalMage"), Def("ENM_Golem") };
            for (int seed = 0; seed < 200; seed++)
            {
                var wave = WaveBudgetPlanner.PlanWave(new SeededRandom(seed), pool, 13, 2, 1);
                Assert.LessOrEqual(WaveBudgetPlanner.Cost(wave), 13, "seed " + seed);
                foreach (WaveEntry e in wave.Where(e => e.Enemy == bat)) Assert.AreEqual(0, e.Count % 3, "Dơi ra theo nhóm 3");
                Assert.LessOrEqual(wave.Where(e => e.Enemy.Role == EnemyRole.Support).Sum(e => e.Count), 1, "Tối đa 1 Support");
            }
        }

        [Test]
        public void Health_ShieldAbsorbsBeforeHealth_AndDoesNotStack()
        {
            var go = new GameObject("ShieldTest");
            var h = go.AddComponent<Health>();
            h.SetMaxHealth(100, true);
            h.AddShield(40, 6f);
            Assert.AreEqual(40, h.Shield);
            DamageResult r1 = h.ApplyDamage(DamageInfo.Simple(30f, Team.Player));
            Assert.AreEqual((0, 30, 100), (r1.Amount, r1.Absorbed, h.Current), "Khiên hấp thụ trước");
            DamageResult r2 = h.ApplyDamage(DamageInfo.Simple(30f, Team.Player));
            Assert.AreEqual((20, 10, 80), (r2.Amount, r2.Absorbed, h.Current), "Phần dư trừ vào máu");
            Assert.AreEqual(0, h.Shield);
            h.AddShield(40, 6f);
            h.AddShield(25, 6f);
            Assert.AreEqual(40, h.Shield, "Không cộng dồn: lấy giá trị lớn hơn");
            Object.DestroyImmediate(go);
        }

        [Test]
        public void ConeTelegraph_InCone()
        {
            Vector3 o = Vector3.zero, f = Vector3.forward;
            Assert.IsTrue(ConeTelegraph.InCone(o, f, 5f, 60f, new Vector3(0f, 0f, 4f)));
            Assert.IsTrue(ConeTelegraph.InCone(o, f, 5f, 60f, new Vector3(1.5f, 0f, 3.5f)), "trong góc 30°");
            Assert.IsFalse(ConeTelegraph.InCone(o, f, 5f, 60f, new Vector3(3.5f, 0f, 2f)), "ngoài góc");
            Assert.IsFalse(ConeTelegraph.InCone(o, f, 5f, 60f, new Vector3(0f, 0f, -3f)), "phía sau");
            Assert.IsFalse(ConeTelegraph.InCone(o, f, 5f, 60f, new Vector3(0f, 0f, 6f)), "quá tầm");
        }

        [Test]
        public void SpiderBoss_TreeHasThreePhases()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/PF_Boss_CrystalSpider.prefab");
            Assert.AreEqual(1600, prefab.GetComponent<Health>().Max, "GDD: 1.600 máu");
            var go = (GameObject)Object.Instantiate(prefab);
            try
            {
                var boss = go.GetComponent<CrystalSpiderBoss>();
                // EditMode không gọi Awake → dựng cây trực tiếp.
                var tree = (MushroomHollow.Gameplay.AI.BT.BehaviorTree)typeof(CrystalSpiderBoss)
                    .GetMethod("BuildTree", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(boss, null);
                var names = tree.Root.Children.Select(c => c.Name).ToArray();
                CollectionAssert.IsSubsetOf(new[] { "Đổi phase", "Phase 1", "Phase 2", "Phase 3" }, names);
                Assert.AreEqual("Nhện Pha Lê", ((IBossController)boss).DisplayName);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DungeonScene_IncludesFloor2()
        {
            string text = System.IO.File.ReadAllText("Assets/_Project/Scenes/Dungeon.unity");
            string guid = AssetDatabase.AssetPathToGUID(Floor2);
            StringAssert.Contains(guid, text, "FloorManager phải có FLR_Floor2 trong danh sách tầng");
            StringAssert.IsMatch(@"_finalFloor: [2-9]", text, "Tầng 2 phải nằm trong run (tầng cuối ≥ 2)");
        }
    }
}
