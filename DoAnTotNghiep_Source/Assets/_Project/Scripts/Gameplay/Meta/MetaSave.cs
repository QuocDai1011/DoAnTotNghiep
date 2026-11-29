using System;
using System.Collections.Generic;

namespace MushroomHollow.Gameplay.Meta
{
    /// <summary>
    /// Dữ liệu tiến trình vĩnh viễn (giữ giữa các run): Bào Tử, cấp nâng cấp, vật phẩm đã mở khóa, nhiệm vụ,
    /// bộ đếm (bộ sưu tập quái, thống kê), cờ cốt truyện, lớp đã chọn. POCO thuần để Newtonsoft Json ghi/đọc
    /// và để test EditMode. Chỉ lưu id (chuỗi), không lưu tham chiếu asset (TDD mục 8).
    /// </summary>
    [Serializable]
    public sealed class MetaSave
    {
        /// <summary>v1: T14 (meta.json). v2: T15 thêm cài đặt, thời gian chơi, thời điểm lưu (SaveService 3 khe).</summary>
        public const int CurrentVersion = 2;

        public int Version = CurrentVersion;
        public int Spores;
        /// <summary>Tổng Bào Tử từng nhận (thống kê, Ốc Sên).</summary>
        public int SporesLifetime;
        public Dictionary<string, int> Upgrades = new();
        public List<string> UnlockedItems = new();
        public List<QuestState> Quests = new();
        /// <summary>Số nhiệm vụ đã giao (làm seed chọn nhiệm vụ kế tiếp, để không lặp lại ngay).</summary>
        public int QuestsIssued;
        public int QuestsCompleted;
        /// <summary>Bộ đếm theo khóa: "kill.enemy.slime_mold", "boss.boss.slime_king", "runs", "wins", "best_floor"...</summary>
        public Dictionary<string, int> Counters = new();
        /// <summary>Cờ cốt truyện / hội thoại đã xem: "story.intro", "story.boss.slime_king"...</summary>
        public List<string> Flags = new();
        public string SelectedClassId = "";
        // ---- v2 (T15) ----
        public float PlayTimeSeconds;
        public string LastSavedUtc = "";
        public MetaSettings Settings = new();
    }

    /// <summary>Cài đặt người chơi (TDD mục 8: settings trong file lưu). Menu cài đặt làm ở T22.</summary>
    [Serializable]
    public sealed class MetaSettings
    {
        public float MusicVolume = 0.7f;
        public float SfxVolume = 0.8f;
        public string Language = "vi";
    }

    /// <summary>Một nhiệm vụ đang nhận ở Bà Già Rêu.</summary>
    [Serializable]
    public sealed class QuestState
    {
        public string TemplateId;
        public int Progress;
        public bool Completed;
    }
}
