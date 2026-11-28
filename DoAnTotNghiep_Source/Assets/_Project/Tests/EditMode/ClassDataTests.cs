using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Classes;
using NUnit.Framework;
using UnityEditor;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T7: dữ liệu 3 lớp khớp bảng chỉ số GDD mục 4, mỗi lớp đủ 4 hành động đúng ô.</summary>
    public class ClassDataTests
    {
        private static ClassDefinition Load(string n) => AssetDatabase.LoadAssetAtPath<ClassDefinition>("Assets/_Project/Data/Classes/" + n + ".asset");

        [TestCase("CLS_Swordsman", 140, 0.15f, 5f, 18f, 1.6f, EnergyType.Rage)]
        [TestCase("CLS_Archer", 95, 0.05f, 6f, 12f, 2.5f, EnergyType.Focus)]
        [TestCase("CLS_Mage", 85, 0f, 5.5f, 10f, 2f, EnergyType.Mana)]
        public void Stats_MatchGdd(string file, int hp, float armor, float speed, float dmg, float aps, EnergyType energy)
        {
            ClassDefinition c = Load(file);
            Assert.IsNotNull(c, file);
            Assert.AreEqual(hp, c.MaxHealth);
            Assert.AreEqual(armor, c.Armor, 0.001f);
            Assert.AreEqual(speed, c.MoveSpeed, 0.001f);
            Assert.AreEqual(dmg, c.BaseDamage, 0.001f);
            Assert.AreEqual(aps, c.AttacksPerSecond, 0.001f);
            Assert.AreEqual(energy, c.Energy);
            Assert.IsNotNull(c.ModelPrefab, "Thiếu model");
        }

        [TestCase("CLS_Swordsman")]
        [TestCase("CLS_Archer")]
        [TestCase("CLS_Mage")]
        public void EachClass_HasThreeAbilitiesInCorrectSlots(string file)
        {
            ClassDefinition c = Load(file);
            Assert.AreEqual(AbilitySlot.Secondary, c.Secondary.Slot);
            Assert.AreEqual(AbilitySlot.Dash, c.Dash.Slot);
            Assert.AreEqual(AbilitySlot.Special, c.Special.Slot);
            Assert.IsTrue(c.Dash.IsDash, "Kỹ năng Space phải là dash (0,2 s bất tử, quyết định 3)");
            Assert.AreEqual(0.2f, c.Dash.InvulnerableTime, 0.001f);
            Assert.AreEqual(100f, c.Special.EnergyCost, 0.001f, "Chiêu Q tốn 100 năng lượng");
        }
    }
}
