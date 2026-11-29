using System.Collections.Generic;

namespace MushroomHollow.Gameplay.Meta
{
    public enum QuestKind : byte
    {
        KillEnemy,      // Key = id quái ("" = quái bất kỳ)
        DefeatBoss,     // Key = id boss
        ClearRooms,
        ReachFloor,     // tiến độ = tầng cao nhất đạt được trong một run
        WinRun,
        CollectGold,
        BossNoPotion,   // hạ boss Key mà run đó chưa dùng quả máu
    }

    public sealed class QuestTemplate
    {
        public readonly string Id;
        public readonly QuestKind Kind;
        public readonly string Key;
        public readonly int Target;
        public readonly int Reward;
        public readonly string Text;

        public QuestTemplate(string id, QuestKind kind, string key, int target, int reward, string text)
        {
            Id = id; Kind = kind; Key = key; Target = target; Reward = reward; Text = text;
        }
    }

    /// <summary>
    /// Nhiệm vụ của Bà Già Rêu (GDD mục 7): luôn có 3 nhiệm vụ; xong một cái được 20–60 Bào Tử (cộng thẳng vào kho,
    /// không bị mất khi gục ngã) và nhiệm vụ mới thay ngay. Hàm thuần trên <see cref="MetaSave"/> để test EditMode.
    /// </summary>
    public static class QuestCatalog
    {
        public const int ActiveCount = 3;

        public static readonly IReadOnlyList<QuestTemplate> All = new[]
        {
            new QuestTemplate("q.kill_slime_50", QuestKind.KillEnemy, "enemy.slime_mold", 50, 30, "Tiêu diệt 50 Slime Mốc"),
            new QuestTemplate("q.kill_spore_20", QuestKind.KillEnemy, "enemy.spore_shooter", 20, 25, "Tiêu diệt 20 Nấm Phun Bào Tử"),
            new QuestTemplate("q.kill_beetle_10", QuestKind.KillEnemy, "enemy.beetle", 10, 30, "Tiêu diệt 10 Bọ Cánh Cứng"),
            new QuestTemplate("q.kill_bat_30", QuestKind.KillEnemy, "enemy.bat", 30, 35, "Tiêu diệt 30 Dơi Đêm"),
            new QuestTemplate("q.kill_golem_8", QuestKind.KillEnemy, "enemy.golem", 8, 40, "Tiêu diệt 8 Golem Đá Nhỏ"),
            new QuestTemplate("q.kill_archer_12", QuestKind.KillEnemy, "enemy.root_archer", 12, 45, "Tiêu diệt 12 Cung Thủ Rễ"),
            new QuestTemplate("q.kill_any_150", QuestKind.KillEnemy, "", 150, 40, "Tiêu diệt 150 quái bất kỳ"),
            new QuestTemplate("q.rooms_25", QuestKind.ClearRooms, "", 25, 30, "Dọn sạch 25 phòng"),
            new QuestTemplate("q.reach_2", QuestKind.ReachFloor, "", 2, 20, "Xuống tới Tầng 2 (Hang Pha Lê)"),
            new QuestTemplate("q.reach_3", QuestKind.ReachFloor, "", 3, 40, "Xuống tới Tầng 3 (Lõi Cây Mẹ)"),
            new QuestTemplate("q.boss_slime", QuestKind.DefeatBoss, "boss.slime_king", 1, 25, "Hạ Vua Slime Mốc"),
            new QuestTemplate("q.boss_spider_nopotion", QuestKind.BossNoPotion, "boss.crystal_spider", 1, 50, "Hạ Nhện Pha Lê mà không dùng quả máu"),
            new QuestTemplate("q.boss_heart", QuestKind.DefeatBoss, "boss.heart_of_mold", 1, 60, "Hạ Trái Tim Mốc"),
            new QuestTemplate("q.gold_500", QuestKind.CollectGold, "", 500, 30, "Nhặt tổng cộng 500 Hạt Vàng"),
            new QuestTemplate("q.win_1", QuestKind.WinRun, "", 1, 60, "Phá đảo một lượt chơi (hạ Trái Tim Mốc)"),
        };

        public static QuestTemplate Find(string id)
        {
            foreach (QuestTemplate q in All) if (q.Id == id) return q;
            return null;
        }

        /// <summary>Bù cho đủ 3 nhiệm vụ đang nhận. Chọn xoay vòng theo số đã giao, bỏ qua nhiệm vụ đang có.</summary>
        public static void EnsureActive(MetaSave d)
        {
            d.Quests.RemoveAll(q => q == null || q.Completed || Find(q.TemplateId) == null);
            int guard = 0;
            while (d.Quests.Count < ActiveCount && guard++ < All.Count * 2)
            {
                // Bước nhảy 7 (nguyên tố cùng nhau với 15) để thứ tự nhiệm vụ trông ngẫu nhiên nhưng tất định.
                QuestTemplate t = All[(d.QuestsIssued * 7) % All.Count];
                d.QuestsIssued++;
                if (d.Quests.Exists(q => q.TemplateId == t.Id)) continue;
                d.Quests.Add(new QuestState { TemplateId = t.Id });
            }
        }

        /// <summary>
        /// Ghi nhận tiến độ. Trả về các nhiệm vụ vừa hoàn thành (đã cộng thưởng vào <see cref="MetaSave.Spores"/>
        /// và được thay bằng nhiệm vụ mới).
        /// </summary>
        public static List<QuestTemplate> Record(MetaSave d, QuestKind kind, string key, int amount, bool absolute = false)
        {
            var done = new List<QuestTemplate>();
            foreach (QuestState q in d.Quests)
            {
                QuestTemplate t = Find(q.TemplateId);
                if (t == null || q.Completed || t.Kind != kind) continue;
                if (!string.IsNullOrEmpty(t.Key) && t.Key != key) continue;
                q.Progress = absolute ? System.Math.Max(q.Progress, amount) : q.Progress + amount;
                if (q.Progress < t.Target) continue;
                q.Progress = t.Target;
                q.Completed = true;
                d.Spores += t.Reward;
                d.SporesLifetime += t.Reward;
                d.QuestsCompleted++;
                done.Add(t);
            }
            if (done.Count > 0) EnsureActive(d);
            return done;
        }
    }
}
