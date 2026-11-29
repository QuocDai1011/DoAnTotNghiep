using System;
using System.Collections.Generic;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Rewards;
using UnityEngine;

namespace MushroomHollow.Gameplay.Village
{
    /// <summary>Một thẻ trong bảng của NPC: nội dung + hành động khi chọn (trả về true nếu thành công).</summary>
    public sealed class MenuEntry
    {
        public ChoiceOption Option;
        public Func<bool> Act;
    }

    /// <summary>
    /// Nội dung bảng lựa chọn của 4 NPC ở làng (GDD mục 2 + 7). Hàm thuần đọc <see cref="MetaProgress"/>, dùng lại bảng chọn chung
    /// của UI (thẻ tắt = chỉ để đọc). Test EditMode gọi trực tiếp.
    /// </summary>
    public static class VillageMenus
    {
        public static readonly Color SmithColor = new(0.95f, 0.6f, 0.3f);
        public static readonly Color ApothecaryColor = new(0.85f, 0.5f, 1f);
        public static readonly Color ElderColor = new(0.5f, 0.85f, 0.5f);
        public static readonly Color SnailColor = new(0.6f, 0.8f, 0.95f);

        public static string Title(NpcRole role, string npcName) => role switch
        {
            NpcRole.Elder => $"{npcName} · Nhiệm vụ   (Bào Tử: {MetaProgress.Spores})",
            NpcRole.Snail => $"{npcName} · Ghi chép",
            _ => $"{npcName}   (Bào Tử: {MetaProgress.Spores})",
        };

        public static List<MenuEntry> For(NpcRole role, IReadOnlyList<ItemDefinition> items) => role switch
        {
            NpcRole.Elder => Elder(),
            NpcRole.Blacksmith => Upgrades(Vendor.Blacksmith, SmithColor),
            NpcRole.Apothecary => Apothecary(items),
            _ => Snail(),
        };

        // ---------- Bà Già Rêu: 3 nhiệm vụ + Phúc Lành Của Rêu ----------
        private static List<MenuEntry> Elder()
        {
            QuestCatalog.EnsureActive(MetaProgress.Data);
            var list = new List<MenuEntry>();
            foreach (QuestState q in MetaProgress.Data.Quests)
            {
                QuestTemplate t = QuestCatalog.Find(q.TemplateId);
                if (t == null) continue;
                list.Add(Info(t.Text, $"{q.Progress}/{t.Target}", $"Thưởng {t.Reward} Bào Tử.\nXong thì nhận ngay, nhiệm vụ mới thay thế.", ElderColor));
            }
            list.AddRange(Upgrades(Vendor.Elder, ElderColor));
            return list;
        }

        // ---------- Thợ Rèn / nâng cấp nói chung ----------
        public static List<MenuEntry> Upgrades(Vendor vendor, Color color)
        {
            var list = new List<MenuEntry>();
            foreach (UpgradeDef u in UpgradeCatalog.All)
            {
                if (u.Vendor != vendor) continue;
                int level = MetaProgress.Level(u.Id);
                int cost = MetaProgress.NextCost(u.Id);
                bool max = cost < 0;
                string id = u.Id;
                list.Add(new MenuEntry
                {
                    Option = new ChoiceOption(u.Name, max ? "Tối đa" : $"{cost} Bào Tử", $"{u.Description}\nCấp {level}/{u.MaxLevel}",
                        color, enabled: !max && MetaProgress.Spores >= cost),
                    Act = () => MetaProgress.TryBuyUpgrade(id),
                });
            }
            return list;
        }

        // ---------- Cô Bán Thuốc: quả máu mang theo + mở khóa vật phẩm (18 món, chia trang 4 món) ----------
        public const int ItemsPerPage = 4;

        /// <summary>Trang đang xem trong bảng Cô Bán Thuốc (giữ giữa các lần mở bảng).</summary>
        public static int ApothecaryPage { get; set; }

        private static List<MenuEntry> Apothecary(IReadOnlyList<ItemDefinition> items)
        {
            List<MenuEntry> list = Upgrades(Vendor.Apothecary, ApothecaryColor);
            var lockable = new List<ItemDefinition>();
            if (items != null) foreach (ItemDefinition it in items) if (it != null && !it.UnlockedByDefault) lockable.Add(it);
            if (lockable.Count == 0) return list;
            int pages = (lockable.Count + ItemsPerPage - 1) / ItemsPerPage;
            ApothecaryPage = ((ApothecaryPage % pages) + pages) % pages;
            for (int i = ApothecaryPage * ItemsPerPage; i < lockable.Count && i < (ApothecaryPage + 1) * ItemsPerPage; i++)
            {
                ItemDefinition it = lockable[i];
                bool unlocked = MetaProgress.IsItemAvailable(it);
                list.Add(new MenuEntry
                {
                    Option = new ChoiceOption(it.DisplayName, unlocked ? "Đã mở khóa" : $"{it.UnlockCost} Bào Tử",
                        $"{RewardRoller.RarityName(it.Rarity)} · {it.Description}\nMở khóa để món này xuất hiện trong hầm ngục.",
                        RewardRoller.RarityColor(it.Rarity), enabled: !unlocked && MetaProgress.Spores >= it.UnlockCost),
                    Act = () => MetaProgress.TryUnlockItem(it),
                });
            }
            if (pages > 1)
            {
                int unlockedCount = lockable.FindAll(MetaProgress.IsItemAvailable).Count;
                list.Add(new MenuEntry
                {
                    Option = new ChoiceOption("Trang sau >", $"Trang {ApothecaryPage + 1}/{pages}", $"Đã mở khóa {unlockedCount}/{lockable.Count} vật phẩm.", ApothecaryColor),
                    Act = () => { ApothecaryPage++; return true; },
                });
            }
            return list;
        }

        // ---------- Chú Ốc Sên: thống kê + bộ sưu tập quái ----------
        private static readonly (string title, (string id, string name)[] list)[] Bestiary =
        {
            ("Rừng Nấm", new[] { ("enemy.slime_mold", "Slime Mốc"), ("enemy.slime_mold_small", "Slime nhỏ"), ("enemy.spore_shooter", "Nấm Phun Bào Tử"), ("enemy.beetle", "Bọ Cánh Cứng"), ("boss.boss.slime_king", "Vua Slime Mốc (boss)") }),
            ("Hang Pha Lê", new[] { ("enemy.bat", "Dơi Đêm"), ("enemy.crystal_mage", "Pháp Sư Pha Lê"), ("enemy.golem", "Golem Đá Nhỏ"), ("boss.boss.crystal_spider", "Nhện Pha Lê (boss)") }),
            ("Lõi Cây Mẹ", new[] { ("enemy.root_archer", "Cung Thủ Rễ"), ("enemy.mother_mold", "Mẹ Đẻ Mốc"), ("boss.boss.heart_of_mold", "Trái Tim Mốc (boss)") }),
        };

        private static List<MenuEntry> Snail()
        {
            var list = new List<MenuEntry>
            {
                Info("Thống kê", "Hành trình",
                    $"Số lượt chơi: {MetaProgress.Get("runs")} · Phá đảo: {MetaProgress.Get("wins")}\n" +
                    $"Tầng sâu nhất: {MetaProgress.Get("best_floor")}\n" +
                    $"Quái đã hạ: {MetaProgress.Get("kills")}\n" +
                    $"Bào Tử từng nhận: {MetaProgress.Data.SporesLifetime}\n" +
                    $"Nhiệm vụ đã xong: {MetaProgress.Data.QuestsCompleted}", SnailColor),
            };
            foreach (var (title, entries) in Bestiary)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var (id, name) in entries)
                {
                    // Khóa đếm: "kill.<id quái>" hoặc "boss.<id boss>".
                    int n = id.StartsWith("boss.") ? MetaProgress.Get(id) : MetaProgress.Get("kill." + id);
                    sb.AppendLine(n > 0 ? $"{name}: {n}" : "???");
                }
                list.Add(Info("Bộ sưu tập", title, sb.ToString().TrimEnd(), SnailColor));
            }
            return list;
        }

        private static MenuEntry Info(string title, string tag, string body, Color color) =>
            new() { Option = new ChoiceOption(title, tag, body, color, enabled: false), Act = null };
    }
}
