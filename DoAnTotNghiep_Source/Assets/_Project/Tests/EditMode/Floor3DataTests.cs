using System.Linq;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Hazards;
using MushroomHollow.Gameplay.Interaction;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T13 – Tầng 3 Lõi Cây Mẹ: dữ liệu tầng, phòng mẫu (bố cục Tầng 2, đồ vật Lõi Cây), quái, boss, scene 3 tầng.</summary>
    public class Floor3DataTests
    {
        private const string Floor3 = "Assets/_Project/Data/Floors/FLR_Floor3.asset";
        private static FloorConfig Cfg => AssetDatabase.LoadAssetAtPath<FloorConfig>(Floor3);
        private static EnemyDefinition Def(string file) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/" + file + ".asset");

        [Test]
        public void FloorConfig_ThemeEnemiesScaling()
        {
            FloorConfig cfg = Cfg;
            Assert.IsNotNull(cfg, "Thiếu FLR_Floor3");
            Assert.AreEqual("Lõi Cây Mẹ", cfg.DisplayName);
            Assert.AreEqual(2.3f, cfg.EnemyHealthMultiplier, 0.001f, "GDD: máu quái Tầng 3 ×2,3");
            Assert.AreEqual(1.6f, cfg.EnemyDamageMultiplier, 0.001f, "GDD: sát thương quái Tầng 3 ×1,6");
            string[] ids = cfg.Enemies.Select(e => e.Id).ToArray();
            CollectionAssert.Contains(ids, "enemy.root_archer");
            CollectionAssert.Contains(ids, "enemy.mother_mold");
        }

        [Test]
        public void RoomTemplates_ReuseFloor2Layout_WithCoreKit()
        {
            RoomTemplate[] t3 = Cfg.Templates;
            RoomTemplate[] t2 = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Project/Data/Floors/FLR_Floor2.asset").Templates;
            CollectionAssert.AreEqual(t2.Select(x => x.Id.Replace("room.f2.", "")).OrderBy(x => x), t3.Select(x => x.Id.Replace("room.f3.", "")).OrderBy(x => x), "Cùng bộ 16 bố cục");
            foreach (RoomTemplate x in t3)
            {
                Assert.IsNotNull(x.Prefab, x.Id);
                Assert.AreEqual(4, x.Prefab.GetComponent<RoomInstance>().Sockets.Count, x.Id);
                Assert.IsNull(x.Prefab.GetComponentInChildren<ExplodingCrystal>(true), x.Id + ": Tầng 3 không có pha lê nổ");
                Assert.IsNull(x.Prefab.GetComponentInChildren<SlipperyZone>(true), x.Id + ": Tầng 3 không có sàn băng");
            }
            Assert.GreaterOrEqual(t3.Count(x => x.Prefab.GetComponentInChildren<RootSpike>(true) != null), 5, "Bẫy rễ đâm");
            Assert.GreaterOrEqual(t3.Count(x => x.Prefab.GetComponentInChildren<SapPuddle>(true) != null), 4, "Vũng nhựa");
            Assert.IsNotNull(t3.Single(x => x.Type == RoomType.Shop).Prefab.GetComponentInChildren<ShopKeeper>(true));
            Assert.IsNotNull(t3.Single(x => x.Type == RoomType.Spring).Prefab.GetComponentInChildren<SpringFountain>(true));

            RoomTemplate boss = t3.Single(x => x.Type == RoomType.Boss);
            var enc = boss.Prefab.GetComponentInChildren<BossEncounter>(true);
            var prefab = (GameObject)new SerializedObject(enc).FindProperty("_bossPrefab").objectReferenceValue;
            Assert.IsNotNull(prefab.GetComponent<HeartOfMoldBoss>(), "Boss Tầng 3 là Trái Tim Mốc");
        }

        [Test]
        public void Enemies_StatsFollowGdd()
        {
            EnemyDefinition archer = Def("ENM_RootArcher"), mother = Def("ENM_MotherMold");
            Assert.AreEqual((55, 14f, EnemyRole.Ranged), (archer.MaxHealth, archer.Damage, archer.Role));
            Assert.AreEqual((100, 0f, EnemyRole.Support, 0f), (mother.MaxHealth, mother.Damage, mother.Role, mother.MoveSpeed), "Mẹ Đẻ Mốc đứng yên, không gây sát thương");
            var brood = mother.Prefab.GetComponent<MotherMoldBrood>();
            Assert.IsNotNull(brood);
            Assert.AreEqual(4, brood.MaxAlive, "Tối đa 4 con đang sống (chốt 28/11/2026)");
            Assert.IsNotNull(brood.ChildPrefab.GetComponent<SlimeSplit>(), "Con là Slime Mốc");
            Assert.IsNotNull(archer.Prefab.GetComponent<Gameplay.Enemies.Attacks.RootArcherAttack>());
        }

        [Test]
        public void HeartBoss_Stats_AndTreeHasThreePhases()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/PF_Boss_HeartOfMold.prefab");
            Assert.AreEqual(2800, prefab.GetComponent<Health>().Max, "GDD: 2.800 máu");
            Assert.IsNull(prefab.GetComponent<UnityEngine.AI.NavMeshAgent>(), "Đứng yên giữa phòng");
            var go = Object.Instantiate(prefab);
            try
            {
                var boss = go.GetComponent<HeartOfMoldBoss>();
                var tree = (Gameplay.AI.BT.BehaviorTree)typeof(HeartOfMoldBoss)
                    .GetMethod("BuildTree", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(boss, null);
                CollectionAssert.IsSubsetOf(new[] { "Đổi phase", "Phase 1", "Phase 2", "Phase 3" }, tree.Root.Children.Select(c => c.Name).ToArray());
                CollectionAssert.AreEqual(new[] { 0.6f, 0.25f }, ((IBossController)boss).PhaseThresholds);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DungeonScene_HasThreeFloors()
        {
            string text = System.IO.File.ReadAllText("Assets/_Project/Scenes/Dungeon.unity");
            foreach (string f in new[] { "FLR_Floor1", "FLR_Floor2", "FLR_Floor3" })
                StringAssert.Contains(AssetDatabase.AssetPathToGUID("Assets/_Project/Data/Floors/" + f + ".asset"), text, f);
            StringAssert.Contains("_finalFloor: 3", text, "Hạ Trái Tim Mốc + qua cổng Tầng 3 mới thắng run");
        }
    }
}
