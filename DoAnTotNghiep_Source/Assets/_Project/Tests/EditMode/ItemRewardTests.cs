using System.Collections.Generic;
using System.Linq;
using MushroomHollow.Core;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Rewards;
using MushroomHollow.Gameplay.Stats;
using NUnit.Framework;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T8: cộng dồn vật phẩm, phước lành 2 cấp, bảng chọn thưởng 30/70 và độ hiếm 60/30/10.</summary>
    public class ItemRewardTests
    {
        private static GameDatabase Db => GameDatabase.Instance;
        private static ItemDefinition Item(string id) => Db.Find<ItemDefinition>(id);
        private static BoonDefinition Boon(string id) => Db.Find<BoonDefinition>(id);

        private static StatSheet Eval(params (string id, int stacks)[] items)
        {
            var sheet = new StatSheet { BaseMaxHealth = 100, BaseArmor = 0.15f, BaseMoveSpeed = 5f, BaseCritChance = 0.05f };
            return Inventory.Evaluate(items.Select(x => (Item(x.id), x.stacks)), sheet);
        }

        [Test]
        public void Database_Has30Items6Boons_UniqueIds()
        {
            Assert.IsNotNull(Db, "Thiếu Resources/GameDatabase");
            Assert.AreEqual(30, Db.Items.Count, "T15: đủ 30 vật phẩm");
            Assert.AreEqual(6, Db.Boons.Count);
            var ids = Db.Items.Select(i => i.Id).Concat(Db.Boons.Select(b => b.Id)).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "Id phải duy nhất");
            Assert.AreEqual(18, Db.Items.Count(i => i.Rarity == ItemRarity.Common), "18 Thường");
            Assert.AreEqual(9, Db.Items.Count(i => i.Rarity == ItemRarity.Rare), "9 Hiếm");
            Assert.AreEqual(3, Db.Items.Count(i => i.Rarity == ItemRarity.Legendary), "3 Huyền thoại");
            foreach (BoonDefinition b in Db.Boons) Assert.IsNotNull(b.Ability, b.Id);
        }

        [TestCase("Assets/_Project/Scenes/Dungeon.unity")]
        [TestCase("Assets/_Project/Scenes/Sandbox_Room.unity")]
        public void Scenes_RewardDirectorIsWired(string scenePath)
        {
            string text = System.IO.File.ReadAllText(scenePath);
            StringAssert.Contains("_orbPrefab:", text, "Scene phải có RewardDirector");
            foreach (string field in new[] { "_orbPrefab", "_goldPrefab", "_healthPrefab" })
                StringAssert.DoesNotContain(field + ": {fileID: 0}", text, $"{scenePath}: {field} chưa được gán");
        }

        [Test]
        public void Stacking_Linear()
        {
            Assert.AreEqual(145, Eval(("item.red_cap", 3)).MaxHealth, "Nấm Đỏ ×3: +45 máu");
            Assert.AreEqual(5f * 1.16f, Eval(("item.wind_feather", 2)).MoveSpeed, 0.0001f, "Lông Vũ ×2: +16% tốc chạy");
            Assert.AreEqual(0.3f, Eval(("item.whetstone", 3)).Bonus(StatType.PrimaryDamagePercent), 0.0001f);
        }

        [Test]
        public void Stacking_BasePlusPerStack()
        {
            Assert.AreEqual(6f, Eval(("item.magic_dew", 3)).Bonus(StatType.HealOnKill), 0.0001f, "Giọt Sương ×3: 2+2+2");
            Assert.AreEqual(0.25f, Eval(("item.storm_eye", 2)).ChainLightningChance, 0.0001f, "Mắt Bão ×2: 15% + 10%");
            Assert.AreEqual(0.4f, Eval(("item.thorn_shell", 2)).Bonus(StatType.ReflectMeleePercent), 0.0001f);
        }

        [Test]
        public void Stacking_UniqueAndCaps()
        {
            Assert.AreEqual(1, Item("item.second_heart").MaxStacks);
            Assert.AreEqual(1f, Eval(("item.second_heart", 3)).Bonus(StatType.ExtraLives), 0.0001f, "Không cộng dồn");
            Assert.AreEqual(0.7f, Eval(("item.halo_ring", 1)).CooldownMultiplier, 0.0001f, "Nhẫn Hào Quang: -30%");
            Assert.AreEqual(0.75f, Eval(("item.bark_armor", 20)).Armor, 0.0001f, "Giáp tối đa 75%");
            Assert.AreEqual(1f, Eval(("item.storm_eye", 20)).ChainLightningChance, 0.0001f, "Cơ hội tối đa 100%");
        }

        [Test]
        public void Boon_TwoLevels_ModifyValues()
        {
            var slam = new BoonModifier(Boon("boon.wide_slam"), 1);
            AbilityDefinition ability = slam.Definition.Ability;
            Assert.AreEqual(3f, slam.ModifyValue(null, ability, AbilityValue.Radius, 2f), 0.0001f, "Cấp 1: ×1,5");
            Assert.AreEqual(0f, slam.ModifyValue(null, ability, AbilityValue.StunOnHit, 0f), 0.0001f);
            slam = new BoonModifier(slam.Definition, 2);
            Assert.AreEqual(4f, slam.ModifyValue(null, ability, AbilityValue.Radius, 2f), 0.0001f, "Cấp 2: ×2");
            Assert.AreEqual(0.5f, slam.ModifyValue(null, ability, AbilityValue.StunOnHit, 0f), 0.0001f);
            Assert.AreEqual(2f, slam.ModifyValue(null, Boon("boon.split_arrow").Ability, AbilityValue.Radius, 2f), "Không sửa kỹ năng khác");

            var bounce = new BoonModifier(Boon("boon.bouncing_fireball"), 2);
            Assert.AreEqual(2f, bounce.ModifyValue(null, bounce.Definition.Ability, AbilityValue.Bounces, 0f));
        }

        [Test]
        public void Rewards_ThreeDistinctCards_SameSeedSameCards()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                List<RewardOffer> a = RewardRoller.RollItems(new SeededRandom(seed), Db.Items, _ => 0);
                List<RewardOffer> b = RewardRoller.RollItems(new SeededRandom(seed), Db.Items, _ => 0);
                Assert.AreEqual(3, a.Count);
                Assert.AreEqual(3, a.Select(o => o.Item).Distinct().Count(), "3 thẻ khác nhau");
                CollectionAssert.AreEqual(a.Select(o => o.Item.Id), b.Select(o => o.Item.Id), "Cùng seed → cùng thẻ");
            }
        }

        [Test]
        public void Rewards_RarityAndKindDistribution()
        {
            var counts = new int[3];
            int boons = 0;
            const int n = 20000;
            var rng = new SeededRandom(42);
            for (int i = 0; i < n; i++)
            {
                counts[(int)RewardRoller.RollRarity(rng, ItemRarity.Common)]++;
                if (RewardRoller.RollKind(rng, true) == RewardKind.Boon) boons++;
            }
            Assert.AreEqual(0.6f, counts[0] / (float)n, 0.02f, "Thường 60%");
            Assert.AreEqual(0.3f, counts[1] / (float)n, 0.02f, "Hiếm 30%");
            Assert.AreEqual(0.1f, counts[2] / (float)n, 0.02f, "Huyền thoại 10%");
            Assert.AreEqual(0.3f, boons / (float)n, 0.02f, "Phước lành 30% / vật phẩm 70%");
            Assert.AreEqual(RewardKind.Item, RewardRoller.RollKind(new SeededRandom(1), false), "Không còn phước lành → luôn vật phẩm");
        }

        [Test]
        public void Rewards_EliteGivesRarePlus_AndSkipsMaxedItems()
        {
            for (int seed = 0; seed < 100; seed++)
                foreach (RewardOffer o in RewardRoller.RollItems(new SeededRandom(seed), Db.Items, _ => 0, ItemRarity.Rare))
                    Assert.AreNotEqual(ItemRarity.Common, o.Item.Rarity, "Tinh anh: từ Hiếm trở lên");

            ItemDefinition heart = Item("item.second_heart");
            for (int seed = 0; seed < 300; seed++)
                foreach (RewardOffer o in RewardRoller.RollItems(new SeededRandom(seed), Db.Items, it => it == heart ? 1 : 0))
                    Assert.AreNotEqual(heart, o.Item, "Đã có Trái Tim Thứ Hai thì không hiện lại");
        }

        [Test]
        public void Rewards_BoonsFilteredByClass_OwnedBoonOffersLevel2()
        {
            ClassDefinition mage = Db.Classes.First(c => c.Id == "class.mage");
            BoonDefinition bounce = Boon("boon.bouncing_fireball");
            List<RewardOffer> offers = RewardRoller.RollBoons(new SeededRandom(3), Db.Boons, mage, b => b == bounce ? 1 : 0);
            Assert.AreEqual(2, offers.Count, "Pháp Sư có 2 phước lành");
            Assert.IsTrue(offers.All(o => o.Boon.Class == mage));
            Assert.AreEqual(2, offers.First(o => o.Boon == bounce).Level, "Đã có cấp 1 → thẻ cấp 2");

            offers = RewardRoller.RollBoons(new SeededRandom(3), Db.Boons, mage, b => b == bounce ? 2 : 0);
            Assert.IsFalse(offers.Any(o => o.Boon == bounce), "Đã cấp 2 thì không hiện nữa");
        }
    }
}
