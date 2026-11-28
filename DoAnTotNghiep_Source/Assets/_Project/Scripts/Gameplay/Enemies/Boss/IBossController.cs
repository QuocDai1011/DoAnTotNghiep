using MushroomHollow.Gameplay.AI.BT;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Boss điều khiển bằng Behavior Tree (Vua Slime Mốc, Nhện Pha Lê, sau này Trái Tim Mốc).
    /// <see cref="BossEncounter"/> chỉ làm việc qua giao diện này nên mỗi tầng gắn boss riêng mà không sửa trận boss.
    /// </summary>
    public interface IBossController
    {
        /// <summary>Tên hiển thị trên thanh máu boss.</summary>
        string DisplayName { get; }
        /// <summary>Mã boss (log CSV, thống kê "bị hạ bởi").</summary>
        string Id { get; }
        Health Health { get; }
        BehaviorTree Tree { get; }
        int Phase { get; }
        /// <summary>Đã vào trận (sau <see cref="Activate"/>).</summary>
        bool IsActive { get; }
        GameObject gameObject { get; }
        /// <summary>Bắt đầu trận (sau đoạn mở màn).</summary>
        void Activate();
        /// <summary>Các ngưỡng máu đổi phase (0..1) để thanh máu boss vẽ vạch.</summary>
        float[] PhaseThresholds { get; }
    }
}
