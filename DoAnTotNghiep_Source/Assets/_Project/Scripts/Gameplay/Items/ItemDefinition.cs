using System;
using System.Collections.Generic;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Stats;
using UnityEngine;

namespace MushroomHollow.Gameplay.Items
{
    /// <summary>Độ hiếm vật phẩm (GDD mục 7): Thường 60%, Hiếm 30%, Huyền thoại 10%.</summary>
    public enum ItemRarity : byte
    {
        Common = 0,
        Rare = 1,
        Legendary = 2,
    }

    /// <summary>
    /// Hiệu ứng của vật phẩm (TDD mục 8: ItemDefinition = id, độ hiếm, biểu tượng, danh sách ItemEffect).
    /// Hiệu ứng chỉ cộng chỉ số vào <see cref="StatSheet"/> theo số lượng cộng dồn; phần "kích hoạt" (sét, hồi máu khi hạ quái...)
    /// do ItemProcHandler đọc chỉ số đó mà chạy. Nhờ vậy cộng dồn chỉ là một phép tính, test được không cần scene.
    /// Lưu bằng [SerializeReference] nên không cần mỗi hiệu ứng một asset.
    /// </summary>
    [Serializable]
    public abstract class ItemEffect
    {
        public abstract void Apply(StatSheet sheet, int stacks);
        public abstract string Describe(int stacks);
    }

    /// <summary>Cộng chỉ số: lần đầu <see cref="Amount"/>, mỗi lần nhặt thêm cộng <see cref="PerExtraStack"/> (tuyến tính: bằng Amount).</summary>
    [Serializable]
    public sealed class StatModifierEffect : ItemEffect
    {
        public StatType Stat;
        public float Amount;
        public float PerExtraStack;

        public float ValueFor(int stacks) => stacks <= 0 ? 0f : Amount + PerExtraStack * (stacks - 1);
        public override void Apply(StatSheet sheet, int stacks) => sheet.Add(Stat, ValueFor(stacks));
        public override string Describe(int stacks) => $"{Stat} +{ValueFor(stacks):0.##}";
    }

    /// <summary>Kích hoạt khi đánh trúng (Mắt Bão: sét; Bào Tử Lửa: đốt cháy). Chỉ là cơ hội cộng vào chỉ số tương ứng.</summary>
    [Serializable]
    public sealed class OnHitProcEffect : ItemEffect
    {
        public StatType ChanceStat = StatType.ChainLightningChance;
        public float Chance = 0.15f;
        public float PerExtraStack = 0.10f;

        public override void Apply(StatSheet sheet, int stacks) => sheet.Add(ChanceStat, stacks <= 0 ? 0f : Chance + PerExtraStack * (stacks - 1));
        public override string Describe(int stacks) => $"{ChanceStat} {(Chance + PerExtraStack * (stacks - 1)) * 100f:0}%";
    }

    /// <summary>Hồi máu mỗi lần hạ quái (Giọt Sương Ma Thuật: 2, +2 mỗi lần).</summary>
    [Serializable]
    public sealed class OnKillHealEffect : ItemEffect
    {
        public float Heal = 2f;
        public float PerExtraStack = 2f;

        public override void Apply(StatSheet sheet, int stacks) => sheet.Add(StatType.HealOnKill, stacks <= 0 ? 0f : Heal + PerExtraStack * (stacks - 1));
        public override string Describe(int stacks) => $"Hồi {Heal + PerExtraStack * (stacks - 1):0} máu mỗi lần hạ quái";
    }

    /// <summary>Hồi sinh 1 lần (Trái Tim Thứ Hai). Không cộng dồn.</summary>
    [Serializable]
    public sealed class ExtraLifeEffect : ItemEffect
    {
        public float ReviveHealthFraction = 0.5f;

        public override void Apply(StatSheet sheet, int stacks) => sheet.Add(StatType.ExtraLives, stacks > 0 ? 1f : 0f);
        public override string Describe(int stacks) => $"Hồi sinh 1 lần với {ReviveHealthFraction * 100f:0}% máu";
    }

    [CreateAssetMenu(menuName = "Mushroom Hollow/Item Definition", fileName = "ITM_New")]
    public sealed class ItemDefinition : DefinitionBase
    {
        [SerializeField] private string _nameKey;
        [SerializeField] private string _displayName;
        [TextArea] [SerializeField] private string _description;
        [SerializeField] private ItemRarity _rarity;
        [SerializeField] private Sprite _icon;
        [Tooltip("Số lần nhặt tối đa (1 = không cộng dồn, ví dụ Trái Tim Thứ Hai).")]
        [SerializeField, Min(1)] private int _maxStacks = 99;
        [SerializeReference] private List<ItemEffect> _effects = new();
        [Header("Mở khóa (Cô Bán Thuốc, T14)")]
        [Tooltip("Có sẵn trong \"kho\" từ đầu. Tắt = phải mở khóa ở làng mới rơi ra / bán trong run.")]
        [SerializeField] private bool _unlockedByDefault = true;
        [SerializeField, Min(0)] private int _unlockCost = 100;

        public string NameKey => _nameKey;
        public string DisplayName => _displayName;
        public string Description => _description;
        public ItemRarity Rarity => _rarity;
        public Sprite Icon => _icon;
        public int MaxStacks => _maxStacks;
        public IReadOnlyList<ItemEffect> Effects => _effects;
        public bool UnlockedByDefault => _unlockedByDefault;
        public int UnlockCost => _unlockCost;

        public void ApplyTo(StatSheet sheet, int stacks)
        {
            foreach (ItemEffect e in _effects) e?.Apply(sheet, stacks);
        }

#if UNITY_EDITOR
        /// <summary>Builder dựng dữ liệu bằng code.</summary>
        public void EditorSetup(string id, string displayName, string description, ItemRarity rarity, int maxStacks, params ItemEffect[] effects)
        {
            UnityEditor.SerializedObject so = new(this);
            so.FindProperty("_id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            _nameKey = id;
            _displayName = displayName;
            _description = description;
            _rarity = rarity;
            _maxStacks = maxStacks;
            _effects = new List<ItemEffect>(effects);
        }
#endif
    }
}
