using System;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Classes;
using UnityEngine;

namespace MushroomHollow.Gameplay.Boons
{
    public enum BoonValueMode : byte
    {
        Add = 0,      // cộng (số mũi tên, số lần nảy, giây đốt cháy...)
        Multiply = 1, // nhân (bán kính ×1,5...)
    }

    /// <summary>Một con số mà phước lành sửa, có giá trị riêng cho cấp 1 và cấp 2 (quyết định 7).</summary>
    [Serializable]
    public struct BoonValue
    {
        public AbilityValue Key;
        public BoonValueMode Mode;
        public float Level1;
        public float Level2;

        public float At(int level) => level >= 2 ? Level2 : Level1;
    }

    /// <summary>
    /// Phước lành (GDD mục 7): nâng cấp gắn vào MỘT kỹ năng của MỘT lớp, có 2 cấp (chọn lại thì lên cấp 2).
    /// Phước lành chỉ là dữ liệu "sửa con số": kỹ năng hỏi <see cref="AbilityContext.Value"/>, phước lành
    /// (qua <see cref="BoonModifier"/>) trả về con số mới. Thêm phước lành mới không phải sửa code kỹ năng
    /// nếu kỹ năng đã có sẵn con số đó.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Boon Definition", fileName = "BON_New")]
    public sealed class BoonDefinition : DefinitionBase
    {
        public const int MaxLevel = 2;

        [SerializeField] private string _nameKey;
        [SerializeField] private string _displayName;
        [TextArea] [SerializeField] private string _descriptionLevel1;
        [TextArea] [SerializeField] private string _descriptionLevel2;
        [SerializeField] private Sprite _icon;
        [SerializeField] private ClassDefinition _class;
        [SerializeField] private AbilityDefinition _ability;
        [SerializeField] private BoonValue[] _values;

        public string NameKey => _nameKey;
        public string DisplayName => _displayName;
        public Sprite Icon => _icon;
        public ClassDefinition Class => _class;
        public AbilityDefinition Ability => _ability;
        public BoonValue[] Values => _values;

        public string DescriptionFor(int level) => level >= 2 ? _descriptionLevel2 : _descriptionLevel1;

#if UNITY_EDITOR
        public void EditorSetup(string id, string displayName, string desc1, string desc2, ClassDefinition cls, AbilityDefinition ability, params BoonValue[] values)
        {
            UnityEditor.SerializedObject so = new(this);
            so.FindProperty("_id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            _nameKey = id;
            _displayName = displayName;
            _descriptionLevel1 = desc1;
            _descriptionLevel2 = desc2;
            _class = cls;
            _ability = ability;
            _values = values;
        }
#endif
    }

    /// <summary>Phước lành đang có trên một nhân vật (cấp hiện tại), đăng ký vào AbilityContext.Modifiers.</summary>
    public sealed class BoonModifier : IAbilityModifier
    {
        public readonly BoonDefinition Definition;
        public int Level { get; internal set; }

        public BoonModifier(BoonDefinition def, int level)
        {
            Definition = def;
            Level = level;
        }

        public float ModifyValue(AbilityContext ctx, AbilityDefinition ability, AbilityValue key, float value)
        {
            if (ability != Definition.Ability || Definition.Values == null) return value;
            foreach (BoonValue v in Definition.Values)
            {
                if (v.Key != key) continue;
                value = v.Mode == BoonValueMode.Multiply ? value * v.At(Level) : value + v.At(Level);
            }
            return value;
        }
    }
}
