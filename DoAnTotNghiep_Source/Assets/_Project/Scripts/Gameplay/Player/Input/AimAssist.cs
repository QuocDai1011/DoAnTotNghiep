using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// Hỗ trợ ngắm cho tay cầm: nếu có quái nằm trong hình nón trước hướng cần phải
    /// (góc <c>maxAngle</c>, tầm <c>maxRange</c>), kéo hướng ngắm về phía quái đó.
    /// Chọn quái lệch góc ít nhất (gần thì được ưu tiên hơn một chút). Hàm thuần, test EditMode được.
    /// </summary>
    public static class AimAssist
    {
        /// <param name="strength">0 = không hỗ trợ, 1 = ngắm thẳng vào quái.</param>
        public static Vector2 Apply(Vector3 origin, Vector2 aim, IReadOnlyList<Vector3> targets,
            float maxAngle, float maxRange, float strength)
        {
            if (strength <= 0f || targets == null || targets.Count == 0 || aim.sqrMagnitude < 0.0001f) return aim;
            aim.Normalize();
            float r2 = maxRange * maxRange;
            float bestScore = float.PositiveInfinity;
            Vector2 best = aim;
            bool found = false;

            for (int i = 0; i < targets.Count; i++)
            {
                Vector2 to = new(targets[i].x - origin.x, targets[i].z - origin.z);
                float d2 = to.sqrMagnitude;
                if (d2 > r2 || d2 < 0.01f) continue;
                float angle = Vector2.Angle(aim, to);
                if (angle > maxAngle) continue;
                // Điểm: góc lệch là chính, khoảng cách chỉ để phân xử khi hai quái gần cùng góc.
                float score = angle + Mathf.Sqrt(d2) * 0.5f;
                if (score < bestScore) { bestScore = score; best = to.normalized; found = true; }
            }
            if (!found) return aim;
            Vector2 result = Vector2.Lerp(aim, best, Mathf.Clamp01(strength));
            return result.sqrMagnitude > 0.0001f ? result.normalized : aim;
        }

        private static readonly List<Vector3> s_positions = new(32);

        /// <summary>Phiên bản dùng danh sách quái đang sống trong <see cref="CombatRegistry"/>.</summary>
        public static Vector2 ApplyToEnemies(Vector3 origin, Vector2 aim, float maxAngle, float maxRange, float strength)
        {
            s_positions.Clear();
            IReadOnlyList<Health> enemies = CombatRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && !enemies[i].IsDead) s_positions.Add(enemies[i].transform.position);
            return Apply(origin, aim, s_positions, maxAngle, maxRange, strength);
        }
    }
}
