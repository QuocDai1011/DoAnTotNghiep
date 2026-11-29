using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Stats;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T15 – SaveService (3 khe, .tmp/.bak, migration) + đủ 30 vật phẩm.</summary>
    public class SaveServiceTests
    {
        private string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "mh_save_" + Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private static MetaSave Sample(int spores)
        {
            var d = new MetaSave { Spores = spores, SporesLifetime = spores * 2, SelectedClassId = "class.mage", PlayTimeSeconds = 1234.5f, QuestsIssued = 4 };
            d.Upgrades["smith.damage"] = 2;
            d.Upgrades["smith.health"] = 3;
            d.UnlockedItems.Add("item.spore_crown");
            d.Quests.Add(new QuestState { TemplateId = "q.rooms_25", Progress = 7 });
            d.Counters["kill.enemy.bat"] = 12;
            d.Flags.Add("seen.elder.intro");
            d.Settings.MusicVolume = 0.25f;
            return d;
        }

        [Test]
        public void SaveThenLoad_IsIdentical()
        {
            var svc = new SaveService(2, _dir);
            MetaSave d = Sample(340);
            svc.Save(d);
            MetaSave l = svc.Load();
            // So sánh toàn bộ nội dung (trừ thời điểm lưu do Save tự điền, đã có trong d).
            Assert.AreEqual(JsonConvert.SerializeObject(d), JsonConvert.SerializeObject(l), "Lưu rồi đọc ra giống hệt");
            Assert.IsTrue(File.Exists(svc.MainPath));
            Assert.IsFalse(File.Exists(svc.TmpPath), "Ghi qua .tmp rồi đổi tên");
            StringAssert.EndsWith("slot2.json", svc.MainPath);
        }

        [Test]
        public void CorruptMainFile_FallsBackToBak()
        {
            var svc = new SaveService(1, _dir);
            svc.Save(Sample(100));
            svc.Save(Sample(200));
            Assert.IsTrue(File.Exists(svc.BakPath), "Lần lưu thứ hai giữ bản cũ thành .bak");
            File.WriteAllText(svc.MainPath, "{ \"Spores\": 2"); // ghi dở dang (mất điện)
            LogAssert.Expect(LogType.Warning, new Regex("SaveService"));
            MetaSave l = svc.Load();
            Assert.IsTrue(svc.LoadedFromBackup);
            Assert.AreEqual(100, l.Spores, "Dùng bản .bak");
        }

        [Test]
        public void Migration_V1MetaJson_ToV2_KeepsData()
        {
            Directory.CreateDirectory(_dir);
            // File T14 (meta.json, phiên bản 1, chưa có Settings/PlayTime).
            string v1 = "{ \"Version\": 1, \"Spores\": 77, \"Upgrades\": { \"smith.dash\": 1 }, \"UnlockedItems\": [\"item.storm_eye\"], " +
                        "\"Counters\": { \"runs\": 5 }, \"SelectedClassId\": \"class.archer\" }";
            File.WriteAllText(Path.Combine(_dir, SaveService.LegacyFileName), v1);
            var slot1 = new SaveService(1, _dir);
            MetaSave d = slot1.Load();
            Assert.AreEqual(MetaSave.CurrentVersion, d.Version);
            Assert.AreEqual((77, 1, 5, "class.archer"), (d.Spores, d.Upgrades["smith.dash"], d.Counters["runs"], d.SelectedClassId));
            Assert.IsNotNull(d.Settings, "v2 thêm cài đặt mặc định");
            Assert.AreEqual(0.7f, d.Settings.MusicVolume, 0.001f);
            Assert.AreEqual(0, new SaveService(2, _dir).Load().Spores, "meta.json cũ chỉ nhập vào khe 1");
        }

        [Test]
        public void ThreeSlots_Independent_PeekAndDelete()
        {
            for (int i = 1; i <= SaveService.SlotCount; i++) new SaveService(i, _dir).Save(Sample(i * 10));
            for (int i = 1; i <= SaveService.SlotCount; i++)
            {
                SlotInfo info = new SaveService(i, _dir).Peek();
                Assert.IsTrue(info.Exists);
                Assert.AreEqual(i * 10, info.Data.Spores);
            }
            var two = new SaveService(2, _dir);
            two.Save(Sample(25));
            two.Delete();
            Assert.IsFalse(two.Peek().Exists, "Xóa khe xóa cả .json và .bak");
            Assert.AreEqual(30, new SaveService(3, _dir).Load().Spores, "Khe khác không ảnh hưởng");
            Assert.AreEqual(0, two.Load().Spores);
        }

        [Test]
        public void Items_Thirty_RaritySplit_UnlockCosts()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/_Project/Resources/GameDatabase.asset");
            Assert.AreEqual(30, db.Items.Count, "GDD: 30 vật phẩm");
            Assert.AreEqual(30, db.Items.Select(i => i.Id).Distinct().Count(), "id không trùng");
            Assert.AreEqual(18, db.Items.Count(i => i.Rarity == ItemRarity.Common), "Thường 60%");
            Assert.AreEqual(9, db.Items.Count(i => i.Rarity == ItemRarity.Rare), "Hiếm 30%");
            Assert.AreEqual(3, db.Items.Count(i => i.Rarity == ItemRarity.Legendary), "Huyền thoại 10%");
            foreach (ItemDefinition it in db.Items.Where(i => !i.UnlockedByDefault))
                Assert.That(it.UnlockCost, Is.InRange(50, 150), it.Id);
            // Mọi loại chỉ số mới (T15) đều có vật phẩm dùng.
            foreach (StatType t in new[] { StatType.CritDamage, StatType.LifeSteal, StatType.GoldOnKill, StatType.SlowOnHitChance, StatType.RoomShield,
                         StatType.EnergyGainPercent, StatType.LowHealthReduction, StatType.HealthDropBonus, StatType.Regen, StatType.ExplodeOnKillChance, StatType.DashLightning })
            {
                var sheet = new StatSheet();
                foreach (ItemDefinition it in db.Items) it.ApplyTo(sheet, 1);
                Assert.Greater(sheet.Bonus(t), 0f, t + " chưa có vật phẩm nào dùng");
            }
        }

        [Test]
        public void StatSheet_CritDamageAndLowHealthCap()
        {
            var s = new StatSheet { BaseCritMultiplier = 1.5f };
            s.Add(StatType.CritDamage, 0.35f);
            Assert.AreEqual(1.85f, s.CritMultiplier, 0.0001f);
            s.Add(StatType.LowHealthReduction, 0.9f);
            Assert.AreEqual(0.5f, s.LowHealthReduction, 0.0001f, "Tối đa 50%");
        }

        [Test]
        public void BuildSettings_MainMenuFirst()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            CollectionAssert.AreEqual(new[] { "Assets/_Project/Scenes/MainMenu.unity", "Assets/_Project/Scenes/Village.unity", "Assets/_Project/Scenes/Dungeon.unity" },
                scenes.Take(3).ToArray());
        }
    }
}
