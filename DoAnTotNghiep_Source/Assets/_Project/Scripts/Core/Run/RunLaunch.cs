namespace MushroomHollow.Core
{
    /// <summary>
    /// Seed cho run sắp bắt đầu, đặt trước khi nạp scene Dungeon (co-op: chủ phòng gửi seed chung cho cả nhóm, T16).
    /// FloorManager lấy ra một lần; 0 = không có, tự chọn seed ngẫu nhiên như chơi đơn.
    /// </summary>
    public static class RunLaunch
    {
        public static int PendingSeed { get; set; }

        /// <summary>Tầng bắt đầu cho run sắp nạp (co-op T19: vào lại đúng tầng của nhóm). 0 = tầng đầu.</summary>
        public static int PendingFloor { get; set; }

        public static int ConsumeFloor()
        {
            int f = PendingFloor;
            PendingFloor = 0;
            return f;
        }

        public static int ConsumeSeed()
        {
            int s = PendingSeed;
            PendingSeed = 0;
            return s;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { PendingSeed = 0; PendingFloor = 0; }
    }
}
