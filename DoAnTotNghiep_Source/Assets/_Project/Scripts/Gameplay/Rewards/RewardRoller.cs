using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Items;
using UnityEngine;

namespace MushroomHollow.Gameplay.Rewards
{
    public enum RewardKind : byte { Item = 0, Boon = 1 }

    /// <summary>Một thẻ trong bảng chọn thưởng.</summary>
    public struct RewardOffer
    {
        public RewardKind Kind;
        public ItemDefinition Item;
        public BoonDefinition Boon;
        /// <summary>Phước lành: cấp sẽ nhận (1 hoặc 2). Vật phẩm: số cộng dồn sau khi nhận.</summary>
        public int Level;

        public string Title => Kind == RewardKind.Item ? Item.DisplayName : Boon.DisplayName + (Level >= 2 ? " (cấp 2)" : "");
        public string Description => Kind == RewardKind.Item ? Item.Description : Boon.DescriptionFor(Level);
        public string Tag => Kind == RewardKind.Item ? RewardRoller.RarityName(Item.Rarity) : "Phước lành · " + (Boon.Ability != null ? Boon.Ability.name.Replace("ABL_", "") : "");
        public Color Color => Kind == RewardKind.Item ? RewardRoller.RarityColor(Item.Rarity) : RewardRoller.BoonColor;
    }

    /// <summary>
    /// Sinh bảng chọn thưởng (GDD mục 7, quyết định 7) theo LootSeed của phòng → cùng seed, cùng phần thưởng.
    /// - Phòng chiến đấu: 30% phước lành, 70% vật phẩm.
    /// - Độ hiếm vật phẩm: Thường 60%, Hiếm 30%, Huyền thoại 10% (phòng Tinh anh/Boss: từ Hiếm trở lên).
    /// - 3 thẻ khác nhau; bỏ vật phẩm đã đạt tối đa cộng dồn và phước lành đã cấp 2; phước lành đã có thì thẻ là "cấp 2".
    /// Hàm thuần, test EditMode được.
    /// </summary>
    public static class RewardRoller
    {
        public const float BoonChance = 0.3f;
        public const int CardCount = 3;
        public static readonly float[] RarityWeights = { 60f, 30f, 10f };
        public static readonly Color BoonColor = new(0.72f, 0.45f, 1f);

        public static RewardKind RollKind(SeededRandom rng, bool boonsAvailable) =>
            boonsAvailable && rng.Chance(BoonChance) ? RewardKind.Boon : RewardKind.Item;

        public static List<RewardOffer> RollItems(SeededRandom rng, IReadOnlyList<ItemDefinition> pool, Func<ItemDefinition, int> stacksOf,
            ItemRarity minRarity = ItemRarity.Common, int count = CardCount)
        {
            var result = new List<RewardOffer>(count);
            var taken = new HashSet<ItemDefinition>();
            var candidates = new List<ItemDefinition>();
            for (int slot = 0; slot < count; slot++)
            {
                ItemRarity rarity = RollRarity(rng, minRarity);
                // Thử độ hiếm đã bốc; hết món ở độ hiếm đó thì hạ dần, rồi nâng dần.
                ItemDefinition pick = null;
                for (int attempt = 0; attempt < 6 && pick == null; attempt++)
                {
                    ItemRarity r = attempt < 3 ? (ItemRarity)Mathf.Max((int)minRarity, (int)rarity - attempt) : (ItemRarity)Mathf.Min(2, (int)rarity + attempt - 2);
                    candidates.Clear();
                    foreach (ItemDefinition it in pool)
                        if (it != null && it.Rarity == r && !taken.Contains(it) && stacksOf(it) < it.MaxStacks) candidates.Add(it);
                    if (candidates.Count > 0) pick = rng.Pick(candidates);
                }
                if (pick == null) break;
                taken.Add(pick);
                result.Add(new RewardOffer { Kind = RewardKind.Item, Item = pick, Level = stacksOf(pick) + 1 });
            }
            return result;
        }

        public static List<RewardOffer> RollBoons(SeededRandom rng, IReadOnlyList<BoonDefinition> pool, ClassDefinition cls,
            Func<BoonDefinition, int> levelOf, int count = CardCount)
        {
            var candidates = AvailableBoons(pool, cls, levelOf);
            rng.Shuffle(candidates);
            var result = new List<RewardOffer>(count);
            for (int i = 0; i < candidates.Count && i < count; i++)
                result.Add(new RewardOffer { Kind = RewardKind.Boon, Boon = candidates[i], Level = levelOf(candidates[i]) + 1 });
            return result;
        }

        public static List<BoonDefinition> AvailableBoons(IReadOnlyList<BoonDefinition> pool, ClassDefinition cls, Func<BoonDefinition, int> levelOf)
        {
            var list = new List<BoonDefinition>();
            if (pool == null) return list;
            foreach (BoonDefinition b in pool)
                if (b != null && b.Class == cls && levelOf(b) < BoonDefinition.MaxLevel) list.Add(b);
            return list;
        }

        public static ItemRarity RollRarity(SeededRandom rng, ItemRarity min)
        {
            float total = 0f;
            for (int i = (int)min; i < RarityWeights.Length; i++) total += RarityWeights[i];
            float r = rng.Range(0f, total);
            for (int i = (int)min; i < RarityWeights.Length; i++)
            {
                r -= RarityWeights[i];
                if (r < 0f) return (ItemRarity)i;
            }
            return ItemRarity.Legendary;
        }

        public static string RarityName(ItemRarity r) => r switch
        {
            ItemRarity.Common => "Thường",
            ItemRarity.Rare => "Hiếm",
            _ => "Huyền thoại",
        };

        public static Color RarityColor(ItemRarity r) => r switch
        {
            ItemRarity.Common => new Color(0.8f, 0.8f, 0.8f),
            ItemRarity.Rare => new Color(0.35f, 0.65f, 1f),
            _ => new Color(1f, 0.7f, 0.15f),
        };
    }
}
