using System.IO;
using System.Linq;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Village;
using NUnit.Framework;
using UnityEditor;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T14 – tiến trình vĩnh viễn: Bào Tử, nâng cấp (bảng GDD mục 7), lưu JSON, nhiệm vụ, mở khóa vật phẩm, bảng NPC, cốt truyện.</summary>
    public class MetaProgressTests
    {
        private MemoryMetaStore _store;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryMetaStore();
            MetaProgress.UseStore(_store);
        }

        [TearDown] public void TearDown() => MetaProgress.UseStore(new MemoryMetaStore());

        [Test]
        public void Upgrades_FollowGddCosts_AndMaxLevel()
        {
            CollectionAssert.AreEqual(new[] { 40, 80, 120, 180, 250 }, UpgradeCatalog.Find(UpgradeCatalog.Damage).Costs);
            CollectionAssert.AreEqual(new[] { 30, 60, 100, 150, 220 }, UpgradeCatalog.Find(UpgradeCatalog.Health).Costs);
            CollectionAssert.AreEqual(new[] { 300 }, UpgradeCatalog.Find(UpgradeCatalog.Dash).Costs);
            CollectionAssert.AreEqual(new[] { 120 }, UpgradeCatalog.Find(UpgradeCatalog.StartPotion).Costs);
            CollectionAssert.AreEqual(new[] { 100, 200, 300 }, UpgradeCatalog.Find(UpgradeCatalog.SporeBonus).Costs);

            Assert.IsFalse(MetaProgress.TryBuyUpgrade(UpgradeCatalog.Damage), "Không đủ Bào Tử");
            MetaProgress.Data.Spores = 1000;
            Assert.IsTrue(MetaProgress.TryBuyUpgrade(UpgradeCatalog.Damage));
            Assert.AreEqual(1, MetaProgress.Level(UpgradeCatalog.Damage));
            Assert.AreEqual(960, MetaProgress.Spores);
            Assert.AreEqual(80, MetaProgress.NextCost(UpgradeCatalog.Damage));
            Assert.IsTrue(MetaProgress.TryBuyUpgrade(UpgradeCatalog.Dash));
            Assert.AreEqual(-1, MetaProgress.NextCost(UpgradeCatalog.Dash), "Lướt né chỉ 1 cấp");
            Assert.IsFalse(MetaProgress.TryBuyUpgrade(UpgradeCatalog.Dash));
            Assert.Greater(_store.Saves, 0, "Mua xong thì lưu ngay");
        }

        [Test]
        public void Spores_ElderBonus_Multiplies()
        {
            Assert.AreEqual(50, MetaProgress.AddSpores(50));
            MetaProgress.Data.Upgrades[UpgradeCatalog.SporeBonus] = 2;
            Assert.AreEqual(60, MetaProgress.AddSpores(50), "+20% Bào Tử");
            Assert.AreEqual(110, MetaProgress.Spores);
            Assert.AreEqual(110, MetaProgress.Data.SporesLifetime);
            Assert.IsFalse(MetaProgress.TrySpend(200));
            Assert.IsTrue(MetaProgress.TrySpend(110));
        }

        [Test]
        public void JsonStore_RoundTrip_AndCorruptFileStartsFresh()
        {
            string dir = Path.Combine(Path.GetTempPath(), "mh_meta_test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new JsonMetaStore(dir);
                var d = new MetaSave { Spores = 123, SelectedClassId = "class.archer" };
                d.Upgrades["smith.damage"] = 3;
                d.UnlockedItems.Add("item.storm_eye");
                d.Counters["kill.enemy.bat"] = 7;
                d.Quests.Add(new QuestState { TemplateId = "q.rooms_25", Progress = 4 });
                store.Save(d);
                MetaSave l = store.Load();
                Assert.AreEqual((123, "class.archer", 3, 7), (l.Spores, l.SelectedClassId, l.Upgrades["smith.damage"], l.Counters["kill.enemy.bat"]));
                CollectionAssert.AreEqual(new[] { "item.storm_eye" }, l.UnlockedItems);
                Assert.AreEqual(4, l.Quests[0].Progress);
                Assert.IsFalse(File.Exists(store.FilePath + ".tmp"), "Ghi qua file tạm rồi thay");

                File.WriteAllText(store.FilePath, "{ hỏng");
                UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("MetaStore"));
                Assert.AreEqual(0, store.Load().Spores, "File hỏng: bắt đầu mới");
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void Quests_ThreeActive_CompleteRewards_AndReplace()
        {
            MetaSave d = MetaProgress.Data;
            Assert.AreEqual(QuestCatalog.ActiveCount, d.Quests.Count);
            Assert.AreEqual(3, d.Quests.Select(q => q.TemplateId).Distinct().Count(), "Không trùng nhiệm vụ");
            foreach (QuestTemplate t in QuestCatalog.All) Assert.That(t.Reward, Is.InRange(20, 60), t.Id);

            QuestState first = d.Quests[0];
            QuestTemplate tpl = QuestCatalog.Find(first.TemplateId);
            int spores = d.Spores;
            var done = QuestCatalog.Record(d, tpl.Kind, tpl.Key, tpl.Target, absolute: tpl.Kind == QuestKind.ReachFloor);
            CollectionAssert.Contains(done, tpl);
            Assert.AreEqual(spores + tpl.Reward, d.Spores, "Thưởng cộng thẳng vào kho");
            Assert.AreEqual(3, d.Quests.Count, "Nhiệm vụ mới thay ngay");
            Assert.IsFalse(d.Quests.Any(q => q.TemplateId == tpl.Id && q.Completed));
            Assert.AreEqual(1, d.QuestsCompleted);
        }

        [Test]
        public void Quests_KeyMustMatch_ReachFloorUsesMax()
        {
            var d = new MetaSave();
            d.Quests.Add(new QuestState { TemplateId = "q.kill_bat_30" });
            d.Quests.Add(new QuestState { TemplateId = "q.reach_3" });
            d.Quests.Add(new QuestState { TemplateId = "q.kill_any_150" });
            QuestCatalog.Record(d, QuestKind.KillEnemy, "enemy.golem", 5);
            Assert.AreEqual(0, d.Quests[0].Progress, "Golem không tính cho nhiệm vụ Dơi");
            Assert.AreEqual(5, d.Quests[2].Progress, "Quái bất kỳ");
            QuestCatalog.Record(d, QuestKind.ReachFloor, "", 2, absolute: true);
            QuestCatalog.Record(d, QuestKind.ReachFloor, "", 1, absolute: true);
            Assert.AreEqual(2, d.Quests[1].Progress, "Tầng sâu nhất, không cộng dồn");
        }

        [Test]
        public void Items_EighteenLocked_UnlockAddsToPool()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/_Project/Resources/GameDatabase.asset");
            ItemDefinition[] locked = db.Items.Where(i => !i.UnlockedByDefault).ToArray();
            Assert.AreEqual(18, locked.Length, "GDD: 18 lần mở khóa (12 vật phẩm có sẵn)");
            Assert.AreEqual(12, MetaProgress.AvailableItems(db.Items).Count);
            ItemDefinition crown = locked.First(i => i.Id == "item.spore_crown");
            Assert.IsFalse(MetaProgress.IsItemAvailable(crown));
            MetaProgress.Data.Spores = crown.UnlockCost;
            Assert.IsTrue(MetaProgress.TryUnlockItem(crown));
            Assert.IsTrue(MetaProgress.IsItemAvailable(crown));
            Assert.AreEqual(0, MetaProgress.Spores);
            Assert.IsFalse(MetaProgress.TryUnlockItem(crown), "Đã mở rồi");
        }

        [Test]
        public void VillageMenus_ShowVendorsContent()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/_Project/Resources/GameDatabase.asset");
            var smith = VillageMenus.For(NpcRole.Blacksmith, db.Items);
            Assert.AreEqual(3, smith.Count, "Thợ Rèn: sát thương, máu, lướt né");
            Assert.IsTrue(smith.All(e => !e.Option.Enabled), "Chưa có Bào Tử thì không mua được");
            MetaProgress.Data.Spores = 40;
            smith = VillageMenus.For(NpcRole.Blacksmith, db.Items);
            Assert.IsTrue(smith[0].Option.Enabled && smith[1].Option.Enabled && !smith[2].Option.Enabled);
            Assert.IsTrue(smith[0].Act());
            Assert.AreEqual(1, MetaProgress.Level(UpgradeCatalog.Damage));

            VillageMenus.ApothecaryPage = 0;
            var apo = VillageMenus.For(NpcRole.Apothecary, db.Items);
            Assert.AreEqual(6, apo.Count, "Quả máu mang theo + 4 vật phẩm/trang + nút Trang sau");
            StringAssert.Contains("1/5", apo[5].Option.Tag, "18 vật phẩm = 5 trang");
            Assert.IsTrue(apo[5].Act());
            Assert.AreEqual(1, VillageMenus.ApothecaryPage);
            var elder = VillageMenus.For(NpcRole.Elder, db.Items);
            Assert.AreEqual(4, elder.Count, "3 nhiệm vụ + Phúc Lành Của Rêu");
            Assert.IsTrue(elder.Take(3).All(e => !e.Option.Enabled), "Thẻ nhiệm vụ chỉ để đọc");
            Assert.AreEqual(4, VillageMenus.For(NpcRole.Snail, db.Items).Count, "Thống kê + bộ sưu tập 3 tầng");
        }

        [Test]
        public void Story_IntroFirst_BossBeatsUnlockByFlag()
        {
            var flags = new System.Collections.Generic.HashSet<string>();
            StoryBeat b = StoryCatalog.NextFor(NpcRole.Elder, flags.Contains);
            Assert.AreEqual("elder.intro", b.Id);
            flags.Add(b.SeenFlag);
            Assert.IsNull(StoryCatalog.NextFor(NpcRole.Elder, flags.Contains), "Chưa hạ boss nào");
            flags.Add("story.boss.crystal_spider");
            Assert.AreEqual("elder.crystal_spider", StoryCatalog.NextFor(NpcRole.Elder, flags.Contains).Id);
            foreach (NpcRole r in new[] { NpcRole.Blacksmith, NpcRole.Apothecary, NpcRole.Snail })
                Assert.IsNotNull(StoryCatalog.NextFor(r, _ => false), r + " có lời giới thiệu");
        }

        [Test]
        public void BuildSettings_VillageThenDungeon()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            int village = scenes.IndexOf("Assets/_Project/Scenes/Village.unity");
            Assert.GreaterOrEqual(village, 0, "Có scene làng");
            Assert.AreEqual("Assets/_Project/Scenes/Dungeon.unity", scenes[village + 1], "Làng → hầm ngục");
            string text = File.ReadAllText(scenes[village]);
            foreach (string type in new[] { "VillageNpc", "ClassStatue", "DungeonGate", "VillageDirector" })
                StringAssert.Contains(type, text, "Scene Village thiếu " + type);
        }
    }
}
