namespace MushroomHollow.Core
{
    /// <summary>
    /// Chặn input gameplay khi đang mở bảng UI (chọn phần thưởng, túi đồ, tạm dừng).
    /// Đếm số nơi đang chặn, nên nhiều bảng mở chồng nhau vẫn đúng.
    /// </summary>
    public static class InputGate
    {
        private static int s_blockers;

        public static bool GameplayBlocked => s_blockers > 0;

        public static void Push() => s_blockers++;

        public static void Pop() => s_blockers = s_blockers > 0 ? s_blockers - 1 : 0;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => s_blockers = 0;
    }
}
