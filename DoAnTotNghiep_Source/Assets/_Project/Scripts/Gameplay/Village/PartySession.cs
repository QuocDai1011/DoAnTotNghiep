namespace MushroomHollow.Gameplay.Village
{
    /// <summary>
    /// Nhóm co-op mà cổng hầm ngục cần biết (Gameplay không tham chiếu Network: tầng Network cài đặt rồi gán vào <see cref="PartySession.Current"/>).
    /// </summary>
    public interface IPartySession
    {
        /// <summary>Đang ở trong phòng co-op (Shared) – cổng đi theo luật của nhóm.</summary>
        bool InParty { get; }

        /// <summary>Lời nhắc ở cổng: "Bấm E: dẫn cả nhóm xuống" / "Chờ chủ phòng..." / "Chưa đủ người sẵn sàng (1/2)".</summary>
        string GatePrompt { get; }

        /// <summary>Người chơi này có mở cổng được không (chỉ chủ phòng, khi mọi người đã sẵn sàng).</summary>
        bool CanEnter { get; }

        /// <summary>Chủ phòng mở cổng: gửi seed chung cho mọi máy rồi cả nhóm cùng nạp scene Dungeon.</summary>
        void RequestEnter();
    }

    public static class PartySession
    {
        public static IPartySession Current { get; set; }

        public static bool Active => Current != null && Current.InParty;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Current = null;
    }
}
