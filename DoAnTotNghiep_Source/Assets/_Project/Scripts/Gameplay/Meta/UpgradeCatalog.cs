using System.Collections.Generic;

namespace MushroomHollow.Gameplay.Meta
{
    public enum Vendor : byte { Blacksmith, Apothecary, Elder }

    /// <summary>Một nâng cấp vĩnh viễn ở làng (GDD mục 7, bảng "Nâng cấp vĩnh viễn").</summary>
    public sealed class UpgradeDef
    {
        public readonly string Id;
        public readonly Vendor Vendor;
        public readonly string Name;
        /// <summary>Mô tả mỗi cấp, {0} = tổng hiệu quả ở cấp hiện tại.</summary>
        public readonly string Description;
        public readonly int[] Costs;

        public UpgradeDef(string id, Vendor vendor, string name, string description, params int[] costs)
        {
            Id = id;
            Vendor = vendor;
            Name = name;
            Description = description;
            Costs = costs;
        }

        public int MaxLevel => Costs.Length;
        public int CostFor(int currentLevel) => currentLevel < Costs.Length ? Costs[currentLevel] : -1;
    }

    /// <summary>
    /// Bảng nâng cấp theo GDD mục 7. Viết bằng code (không phải ScriptableObject) vì ít, cố định và cần test được;
    /// file lưu chỉ ghi id + cấp. Mục tiêu cân bằng: mua hết sau khoảng 15–20 run.
    /// </summary>
    public static class UpgradeCatalog
    {
        public const string Damage = "smith.damage";
        public const string Health = "smith.health";
        public const string Dash = "smith.dash";
        public const string StartPotion = "apothecary.start_potion";
        public const string SporeBonus = "elder.spore_bonus";

        public const float DamagePerLevel = 0.05f;
        public const int HealthPerLevel = 10;
        public const float SporeBonusPerLevel = 0.10f;

        public static readonly IReadOnlyList<UpgradeDef> All = new[]
        {
            new UpgradeDef(Damage, Vendor.Blacksmith, "Mài Vũ Khí", "+5% sát thương mỗi cấp", 40, 80, 120, 180, 250),
            new UpgradeDef(Health, Vendor.Blacksmith, "Áo Giáp Nấm", "+10 máu tối đa mỗi cấp", 30, 60, 100, 150, 220),
            new UpgradeDef(Dash, Vendor.Blacksmith, "Giày Rễ Nhanh", "+1 lần lướt né liên tiếp", 300),
            new UpgradeDef(StartPotion, Vendor.Apothecary, "Quả Máu Mang Theo", "Bắt đầu run với 1 quả máu (tự dùng khi còn dưới 30% máu, hồi 40%)", 120),
            new UpgradeDef(SporeBonus, Vendor.Elder, "Phúc Lành Của Rêu", "+10% Bào Tử nhận được mỗi cấp", 100, 200, 300),
        };

        public static UpgradeDef Find(string id)
        {
            foreach (UpgradeDef u in All) if (u.Id == id) return u;
            return null;
        }
    }
}
