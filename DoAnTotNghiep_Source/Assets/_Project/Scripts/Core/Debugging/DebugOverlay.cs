namespace MushroomHollow.Core
{
    /// <summary>
    /// Bật/tắt mọi bảng debug OnGUI (thông số nhân vật, ghép tầng, đợt quái...) bằng phím F1.
    /// Mặc định tắt để màn hình giống bản chơi thật; các bảng này chỉ được biên dịch trong Editor / Development Build.
    /// </summary>
    public static class DebugOverlay
    {
        public static bool Visible { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Visible = false;
    }
}
