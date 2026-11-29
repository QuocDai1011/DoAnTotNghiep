using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Meta;

namespace MushroomHollow.Gameplay.Village
{
    /// <summary>Yêu cầu UI hiện hội thoại (khung dưới màn hình, bấm để qua câu). Xong thì gọi <see cref="OnFinished"/>.</summary>
    public readonly struct DialogueRequested : IEvent
    {
        public readonly string Speaker;
        public readonly string[] Lines;
        public readonly Action OnFinished;

        public DialogueRequested(string speaker, string[] lines, Action onFinished)
        {
            Speaker = speaker;
            Lines = lines;
            OnFinished = onFinished;
        }
    }

    public enum NpcRole : byte { Elder, Blacksmith, Apothecary, Snail }

    /// <summary>Một đoạn hội thoại mở theo tiến độ (GDD mục 2: hạ boss lần đầu mở một đoạn hội thoại mới).</summary>
    public sealed class StoryBeat
    {
        public readonly string Id;
        public readonly NpcRole Npc;
        /// <summary>Cờ cần có trước (rỗng = có ngay).</summary>
        public readonly string RequiresFlag;
        public readonly string[] Lines;

        public StoryBeat(string id, NpcRole npc, string requiresFlag, params string[] lines)
        {
            Id = id; Npc = npc; RequiresFlag = requiresFlag; Lines = lines;
        }

        public string SeenFlag => "seen." + Id;
    }

    /// <summary>
    /// Cốt truyện nhẹ kể qua hội thoại ngắn ở làng (GDD mục 2): giới thiệu, rồi mỗi lần hạ một boss lần đầu
    /// mở một đoạn mới ở Bà Già Rêu. Mỗi đoạn chỉ hiện một lần (cờ "seen.*" trong file lưu).
    /// </summary>
    public static class StoryCatalog
    {
        public static readonly IReadOnlyList<StoryBeat> All = new[]
        {
            new StoryBeat("elder.intro", NpcRole.Elder, "",
                "Tỉnh rồi à, Tiểu Hiệp Sĩ? Cây Mẹ đã ban cho cháu một Phôi Sáng.",
                "Nấm Mốc Đen đang ăn dần rễ của Cây Mẹ. Sinh vật hiền lành dưới đó đều hóa thành quái.",
                "Mỗi lần gục ngã trong hầm, Phôi Sáng sẽ đưa cháu về làng. Hãy mang Bào Tử về để cả làng giúp cháu mạnh hơn.",
                "Bà có vài việc cần nhờ. Xong việc, bà trả bằng Bào Tử."),
            new StoryBeat("elder.slime_king", NpcRole.Elder, "story.boss.slime_king",
                "Vua Slime Mốc đã tan rồi sao? Rừng Nấm sẽ thở lại được một chút.",
                "Nhưng mốc đã lan xuống Hang Pha Lê. Ánh sáng ở đó lạnh lắm, cẩn thận sàn trơn và pha lê nổ."),
            new StoryBeat("elder.crystal_spider", NpcRole.Elder, "story.boss.crystal_spider",
                "Con Nhện Pha Lê... bà nghe tiếng nó vỡ vụn tận đây.",
                "Dưới Hang Pha Lê là Lõi Cây Mẹ. Nguồn gốc của Mốc Đen nằm ở đó: một trái tim đang đập."),
            new StoryBeat("elder.heart", NpcRole.Elder, "story.boss.heart_of_mold",
                "Trái Tim Mốc đã ngừng đập. Cây Mẹ đang lành lại rồi, cháu nghe thấy không?",
                "Nhưng bào tử mốc vẫn còn bay đâu đó. Khi nào sẵn sàng, cháu có thể xuống hầm lần nữa."),
            new StoryBeat("smith.intro", NpcRole.Blacksmith, "",
                "Nấm Hương đây! Mang Bào Tử tới, ta rèn cho cháu vũ khí sắc hơn và áo giáp dày hơn.",
                "Nâng cấp ở đây giữ mãi, kể cả khi cháu gục ngã."),
            new StoryBeat("apothecary.intro", NpcRole.Apothecary, "",
                "Chào cháu! Đom Đóm ta biết công thức của nhiều món đồ lạ.",
                "Trả Bào Tử để ta mở khóa chúng: từ lần sau chúng sẽ xuất hiện trong hầm ngục. Ta cũng gói sẵn quả máu cho cháu."),
            new StoryBeat("snail.intro", NpcRole.Snail, "",
                "Ốc Sên Ghi Chép, hân hạnh... chậm rãi... hân hạnh.",
                "Ta ghi lại mọi con quái cháu đã hạ và mọi chuyến đi. Muốn xem thì cứ hỏi."),
        };

        /// <summary>Đoạn hội thoại kế tiếp chưa xem của NPC (null nếu hết).</summary>
        public static StoryBeat NextFor(NpcRole npc, Func<string, bool> hasFlag)
        {
            foreach (StoryBeat b in All)
            {
                if (b.Npc != npc || hasFlag(b.SeenFlag)) continue;
                if (!string.IsNullOrEmpty(b.RequiresFlag) && !hasFlag(b.RequiresFlag)) continue;
                return b;
            }
            return null;
        }

        public static StoryBeat NextFor(NpcRole npc) => NextFor(npc, MetaProgress.HasFlag);
    }
}
