using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Hệ số chỉ số quái theo tầng (GDD mục 3: máu ×1,0 / ×1,6 / ×2,3; sát thương ×1,0 / ×1,3 / ×1,6).
    /// FloorManager đặt khi ghép tầng; EnemyBrain đọc khi quái xuất hiện, EnemyAttack khi ra đòn.
    /// Boss có chỉ số riêng theo thiết kế nên không nhân.
    /// Co-op (T17): chỉ Master Client chạy quái nên giá trị này chỉ cần đúng trên máy đó.
    /// </summary>
    public static class EnemyScaling
    {
        public static float HealthMultiplier { get; private set; } = 1f;
        public static float DamageMultiplier { get; private set; } = 1f;

        public static void Set(float health, float damage)
        {
            HealthMultiplier = Mathf.Max(0.1f, health);
            DamageMultiplier = Mathf.Max(0.1f, damage);
        }

        /// <summary>Số người chơi trong nhóm co-op (T18). Tầng Network cập nhật; chơi đơn = 1.</summary>
        public static int PartySize { get; set; } = 1;

        /// <summary>Hệ số máu theo số người (Lộ trình T18): ×1,0 / 1,7 / 2,3 / 2,9.</summary>
        public static float PartyHealthFactor(int players) => players switch
        {
            <= 1 => 1f,
            2 => 1.7f,
            3 => 2.3f,
            _ => 2.9f,
        };

        /// <summary>Mỗi người thêm vào nhóm: thêm 1 quái mỗi đợt.</summary>
        public static int ExtraEnemiesPerWave => Mathf.Max(0, PartySize - 1);

        public static int ScaleHealth(int baseHealth) => Mathf.Max(1, Mathf.RoundToInt(baseHealth * HealthMultiplier * PartyHealthFactor(PartySize)));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode() { Set(1f, 1f); PartySize = 1; }
    }
}
