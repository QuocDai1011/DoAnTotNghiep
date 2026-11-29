using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Điểm chặn mạng cho mọi sát thương và hiệu ứng trạng thái (T17). Gameplay không tham chiếu Fusion:
    /// tầng Network cài đặt rồi gán vào <see cref="NetGate.Current"/>. Không có cổng (chơi offline, test) = mọi thứ chạy cục bộ.
    /// Quy tắc (Lộ trình 3.5, T17): quái chỉ được mô phỏng ở Master Client; máu người chơi do chính máy người đó giữ.
    /// </summary>
    public interface INetGate
    {
        /// <summary>Máy này mô phỏng quái (Master Client, chơi đơn).</summary>
        bool IsAuthority { get; }

        /// <summary>
        /// Gọi đầu <see cref="Health.ApplyDamage"/>. Trả về true nếu mạng đã xử lý (chuyển đi / chặn) –
        /// khi đó <paramref name="result"/> là kết quả trả cho người gây sát thương.
        /// </summary>
        bool InterceptDamage(Health target, in DamageInfo info, out DamageResult result);

        /// <summary>Gọi đầu <see cref="StatusEffectHandler.Apply"/>. True = đã chuyển cho Master / bỏ qua.</summary>
        bool InterceptStatus(StatusEffectHandler target, StatusType type, float duration, GameObject source, float magnitude);
    }

    public static class NetGate
    {
        public static INetGate Current { get; set; }

        /// <summary>Máy này được chạy AI quái, tách slime, sinh đợt quái... (true khi không có mạng).</summary>
        public static bool IsAuthority => Current == null || Current.IsAuthority;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Current = null;
    }
}
