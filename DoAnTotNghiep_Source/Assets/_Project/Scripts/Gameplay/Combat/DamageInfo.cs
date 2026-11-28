using System;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    public enum Team : byte
    {
        Neutral = 0,
        Player = 1,
        Enemy = 2,
    }

    public enum DamageType : byte
    {
        Physical = 0,
        Fire = 1,   // Cháy, Cầu Lửa Nấm
        Poison = 2, // Độc
        True = 3,   // bỏ qua giáp
    }

    [Flags]
    public enum DamageFlags : byte
    {
        None = 0,
        IgnoreArmor = 1 << 0,
        /// <summary>Không nháy trắng, không bật lùi, không hit-stop (sát thương theo thời gian).</summary>
        NoHitReaction = 1 << 1,
        IgnoreInvulnerability = 1 << 2,
        /// <summary>Sát thương do vật phẩm/hiệu ứng kích hoạt (sét, phản đòn): không kích hoạt tiếp vật phẩm khác, tránh vòng lặp.</summary>
        Proc = 1 << 3,
        /// <summary>Đến từ đòn thường (Bào Tử Lửa chỉ kích hoạt với đòn thường).</summary>
        Primary = 1 << 4,
    }

    /// <summary>
    /// Toàn bộ thông tin của một lần gây sát thương (TDD mục 4). Mọi sát thương đều đi qua struct này
    /// và <see cref="DamageCalculator"/>, nên dễ cân bằng, dễ test và dễ chuyển lên mạng (T17).
    /// </summary>
    public struct DamageInfo
    {
        public GameObject Source;
        public Team SourceTeam;
        /// <summary>B: sát thương gốc của đòn (đã nhân hệ số đòn, ví dụ 200% ở nhát 3).</summary>
        public float BaseDamage;
        /// <summary>ΣM: tổng các phần trăm tăng sát thương (0,25 = +25%). Quyết định 9: mọi nguồn cộng chung.</summary>
        public float BonusPercent;
        public bool IsCritical;
        /// <summary>C khi chí mạng (1,5 hoặc 2,0). Không chí mạng thì bỏ qua.</summary>
        public float CritMultiplier;
        public DamageType Type;
        /// <summary>Hướng đòn trên mặt sàn (từ người đánh tới mục tiêu), dùng cho bật lùi và khiên.</summary>
        public Vector3 Direction;
        /// <summary>Tốc độ bật lùi ban đầu (m/s). 0 = không bật lùi.</summary>
        public float Knockback;
        public Vector3 HitPoint;
        public DamageFlags Flags;

        public readonly bool Has(DamageFlags flag) => (Flags & flag) != 0;

        public static DamageInfo Simple(float baseDamage, Team sourceTeam = Team.Neutral, GameObject source = null) => new()
        {
            Source = source,
            SourceTeam = sourceTeam,
            BaseDamage = baseDamage,
            CritMultiplier = 1f,
        };
    }

    /// <summary>Kết quả sau khi mục tiêu nhận sát thương.</summary>
    public struct DamageResult
    {
        /// <summary>Sát thương thực trừ vào máu (sau giáp, giảm, khiên hấp thụ).</summary>
        public int Amount;
        /// <summary>Phần khiên hấp thụ mất (Health.Shield).</summary>
        public int Absorbed;
        public int RemainingHealth;
        public bool Killed;
        /// <summary>Bị chặn hoàn toàn (đang bất tử, đã chết, đỡ đúng lúc...).</summary>
        public bool Blocked;
        /// <summary>Bị chặn vì khiên giảm 100% (đỡ đúng lúc). Đạn bị hủy thay vì bay xuyên qua.</summary>
        public bool Parried;
        public bool IsCritical;
    }

    /// <summary>Nguồn giảm sát thương R (khiên, Vòng Sáng...). Health lấy giá trị lớn nhất (quyết định 9).</summary>
    public interface IDamageReducer
    {
        /// <summary>Tỉ lệ giảm 0..1 cho đòn này (ví dụ khiên chỉ chặn đòn phía trước).</summary>
        float GetReduction(in DamageInfo info);
    }
}
