using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Danh sách các Health đang bật theo phe. Perception của quái duyệt danh sách người chơi
    /// (thay vì OverlapSphere), hỗ trợ ngắm của tay cầm duyệt danh sách quái.
    /// Health tự đăng ký trong OnEnable/OnDisable nên quái lấy từ pool cũng tự vào/ra.
    /// </summary>
    public static class CombatRegistry
    {
        private static readonly List<Health> s_players = new();
        private static readonly List<Health> s_enemies = new();

        public static IReadOnlyList<Health> Players => s_players;
        public static IReadOnlyList<Health> Enemies => s_enemies;

        public static IReadOnlyList<Health> ForTeam(Team team) => team == Team.Player ? s_players : s_enemies;

        /// <summary>
        /// Nhân vật do máy này điều khiển (không phải bản sao của người chơi khác – co-op T17).
        /// HUD, camera, nhặt đồ, tương tác, tiến trình run đều dùng nhân vật này.
        /// </summary>
        public static Health LocalPlayer
        {
            get
            {
                for (int i = 0; i < s_players.Count; i++)
                    if (s_players[i] != null && !s_players[i].IsProxy) return s_players[i];
                return null;
            }
        }

        internal static void Register(Health health)
        {
            List<Health> list = ListFor(health.Team);
            if (list != null && !list.Contains(health)) list.Add(health);
        }

        internal static void Unregister(Health health)
        {
            s_players.Remove(health);
            s_enemies.Remove(health);
        }

        private static List<Health> ListFor(Team team) => team switch
        {
            Team.Player => s_players,
            Team.Enemy => s_enemies,
            _ => null,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode()
        {
            s_players.Clear();
            s_enemies.Clear();
        }
    }
}
