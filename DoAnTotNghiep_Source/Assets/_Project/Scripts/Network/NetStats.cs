using Photon.Client;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Đo băng thông và độ trễ của phiên co-op (T19, Lộ trình: "đo băng thông"). NetSession lấy mẫu mỗi giây từ bộ đếm
    /// cộng dồn của Photon peer (BytesIn/BytesOut, gồm cả phần đầu gói) và RTT do peer đo. Đơn vị: byte/giây, mili giây.
    /// </summary>
    public static class NetStats
    {
        private static long s_lastIn = -1, s_lastOut = -1;
        private static float s_lastTime;

        public static int Samples { get; private set; }
        public static float SumIn { get; private set; }
        public static float SumOut { get; private set; }
        public static float SumRtt { get; private set; }
        public static float MaxIn { get; private set; }
        public static float MaxOut { get; private set; }
        /// <summary>Byte/giây nhận vào ở mẫu gần nhất.</summary>
        public static float LastIn { get; private set; }
        public static float LastOut { get; private set; }
        /// <summary>RTT (ms) ở mẫu gần nhất.</summary>
        public static float LastRtt { get; private set; }

        public static float AvgIn => Samples > 0 ? SumIn / Samples : 0f;
        public static float AvgOut => Samples > 0 ? SumOut / Samples : 0f;
        public static float AvgRtt => Samples > 0 ? SumRtt / Samples : 0f;

        public static void Reset()
        {
            Samples = 0;
            SumIn = SumOut = SumRtt = MaxIn = MaxOut = LastIn = LastOut = LastRtt = 0f;
            s_lastIn = s_lastOut = -1;
        }

        /// <summary>Lấy một mẫu (gọi khoảng mỗi giây). Mẫu đầu chỉ lấy mốc.</summary>
        public static bool Sample(PhotonPeer peer)
        {
            if (peer == null) return false;
            float now = Time.unscaledTime;
            long bin = peer.BytesIn, bout = peer.BytesOut;
            if (s_lastIn < 0 || bin < s_lastIn) { s_lastIn = bin; s_lastOut = bout; s_lastTime = now; return false; }
            float dt = Mathf.Max(0.001f, now - s_lastTime);
            LastIn = (bin - s_lastIn) / dt;
            LastOut = (bout - s_lastOut) / dt;
            LastRtt = peer.RoundTripTime;
            s_lastIn = bin;
            s_lastOut = bout;
            s_lastTime = now;
            Samples++;
            SumIn += LastIn;
            SumOut += LastOut;
            SumRtt += LastRtt;
            MaxIn = Mathf.Max(MaxIn, LastIn);
            MaxOut = Mathf.Max(MaxOut, LastOut);
            return true;
        }

        public static string Summary() =>
            $"{Samples} mẫu · nhận TB {AvgIn / 1024f:0.0} KB/s (đỉnh {MaxIn / 1024f:0.0}) · gửi TB {AvgOut / 1024f:0.0} KB/s (đỉnh {MaxOut / 1024f:0.0}) · RTT TB {AvgRtt:0} ms";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();
    }
}
