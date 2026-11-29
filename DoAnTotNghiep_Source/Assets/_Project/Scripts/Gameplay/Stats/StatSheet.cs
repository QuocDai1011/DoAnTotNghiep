using System;

namespace MushroomHollow.Gameplay.Stats
{
    /// <summary>Các chỉ số vật phẩm (và sau này nâng cấp ở làng) cộng vào.</summary>
    public enum StatType : byte
    {
        MaxHealthFlat = 0,          // +máu tối đa
        MoveSpeedPercent = 1,       // +% tốc chạy
        PrimaryDamagePercent = 2,   // +% sát thương đòn thường (ΣM)
        DamagePercent = 3,          // +% mọi sát thương (ΣM)
        CritChance = 4,             // +tỉ lệ chí mạng (0,05 = 5%)
        ArmorFlat = 5,              // +giáp (0,08 = 8%)
        CooldownReduction = 6,      // giảm hồi chiêu (0,3 = 30%)
        GoldGainPercent = 7,        // +% Hạt Vàng nhặt được
        HealOnKill = 8,             // hồi máu mỗi lần hạ quái
        ChainLightningChance = 9,   // cơ hội đòn đánh phóng sét
        ReflectMeleePercent = 10,   // phản % sát thương cận chiến nhận vào
        IgniteOnHitChance = 11,     // cơ hội đốt cháy khi đánh thường
        ExtraLives = 12,            // số lần hồi sinh
        // ---- T15: 18 vật phẩm mới ----
        CritDamage = 13,            // +hệ số chí mạng (0,15 = ×1,5 → ×1,65)
        LifeSteal = 14,             // hồi máu = % sát thương gây ra
        GoldOnKill = 15,            // +Hạt Vàng mỗi lần hạ quái
        SlowOnHitChance = 16,       // cơ hội làm chậm 30% trong 1,5 s khi đánh trúng
        RoomShield = 17,            // khiên hấp thụ khi vào phòng chiến đấu
        EnergyGainPercent = 18,     // +% năng lượng nhận được
        LowHealthReduction = 19,    // giảm sát thương nhận khi dưới 40% máu
        HealthDropBonus = 20,       // +cơ hội quái rơi quả máu nhỏ
        Regen = 21,                 // hồi % máu tối đa mỗi giây khi 3 s không trúng đòn
        ExplodeOnKillChance = 22,   // cơ hội quái bị hạ nổ vùng
        DashLightning = 23,         // sát thương sét lên quái gần khi lướt né
    }

    /// <summary>
    /// Bảng chỉ số = giá trị gốc (lớp) + tổng các bộ cộng (vật phẩm). Lớp C# thuần để test EditMode
    /// (cộng dồn vật phẩm). PlayerStats đẩy kết quả sang Health, PlayerController, CombatStats, AbilityRunner.
    /// </summary>
    public sealed class StatSheet
    {
        private static readonly int Count = Enum.GetValues(typeof(StatType)).Length;

        private readonly float[] _bonus = new float[Count];

        public float BaseMaxHealth, BaseArmor, BaseMoveSpeed, BaseCritChance;
        public float BaseCritMultiplier = 1.5f;

        public void ClearBonuses() => Array.Clear(_bonus, 0, _bonus.Length);

        public void Add(StatType type, float value) => _bonus[(int)type] += value;

        public float Bonus(StatType type) => _bonus[(int)type];

        // ---- Giá trị cuối ----
        public int MaxHealth => Math.Max(1, (int)Math.Round(BaseMaxHealth + Bonus(StatType.MaxHealthFlat)));
        public float Armor => Math.Clamp(BaseArmor + Bonus(StatType.ArmorFlat), 0f, Combat.DamageCalculator.MaxArmor);
        public float MoveSpeed => BaseMoveSpeed * (1f + Bonus(StatType.MoveSpeedPercent));
        public float CritChance => Math.Clamp(BaseCritChance + Bonus(StatType.CritChance), 0f, 1f);
        public float CritMultiplier => Math.Max(1f, BaseCritMultiplier + Bonus(StatType.CritDamage));
        public float EnergyGainMultiplier => 1f + Bonus(StatType.EnergyGainPercent);
        /// <summary>Giảm sát thương khi máu thấp, tối đa 50%.</summary>
        public float LowHealthReduction => Math.Clamp(Bonus(StatType.LowHealthReduction), 0f, 0.5f);
        /// <summary>Giảm hồi chiêu, tối đa 60% để kỹ năng không thành vô hạn.</summary>
        public float CooldownMultiplier => 1f - Math.Clamp(Bonus(StatType.CooldownReduction), 0f, 0.6f);
        public float GoldMultiplier => 1f + Bonus(StatType.GoldGainPercent);
        public float ChainLightningChance => Math.Clamp(Bonus(StatType.ChainLightningChance), 0f, 1f);
        public float IgniteChance => Math.Clamp(Bonus(StatType.IgniteOnHitChance), 0f, 1f);
    }
}
