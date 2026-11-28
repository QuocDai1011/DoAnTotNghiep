using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Hit-stop: dừng hình rất ngắn khi đánh trúng (GDD mục 10: 50–80 ms, chí mạng 120 ms),
    /// tạo cảm giác đòn "nặng tay". Làm bằng Time.timeScale = 0 rồi khôi phục theo thời gian thực.
    /// Nhiều lần gọi chồng nhau thì lấy thời điểm kết thúc muộn nhất (không cộng dồn).
    ///
    /// Lưu ý co-op (T17): không được dừng thời gian toàn cục khi chơi mạng; lúc đó chỉ đóng băng
    /// hoạt ảnh của người đánh và mục tiêu. Tắt bằng <see cref="Enabled"/> = false.
    /// </summary>
    public static class HitStop
    {
        /// <summary>Tắt khi chơi co-op hoặc khi người chơi tắt trong Cài đặt.</summary>
        public static bool Enabled { get; set; } = true;

        public static bool IsActive { get; private set; }

        private static float s_endRealtime;
        private static float s_restoreScale = 1f;
        private static HitStopRunner s_runner;

        public static void Trigger(float seconds)
        {
            if (!Enabled || seconds <= 0f) return;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Paused) return;

            if (!IsActive)
            {
                s_restoreScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                IsActive = true;
            }
            s_endRealtime = Mathf.Max(s_endRealtime, Time.unscaledTime + seconds);
            Time.timeScale = 0f;
            EnsureRunner();
        }

        /// <summary>Kết thúc ngay (đổi scene, mở menu tạm dừng).</summary>
        public static void Cancel()
        {
            if (!IsActive) return;
            IsActive = false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Paused) Time.timeScale = s_restoreScale;
        }

        internal static void Tick()
        {
            if (IsActive && Time.unscaledTime >= s_endRealtime) Cancel();
        }

        private static void EnsureRunner()
        {
            if (s_runner != null) return;
            var go = new GameObject("[HitStop]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            s_runner = go.AddComponent<HitStopRunner>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode()
        {
            IsActive = false;
            s_endRealtime = 0f;
            s_restoreScale = 1f;
            s_runner = null;
            Enabled = true;
        }

        private sealed class HitStopRunner : MonoBehaviour
        {
            private void Update() => Tick();
            private void OnDestroy() { if (IsActive) Cancel(); }
        }
    }
}
