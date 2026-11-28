using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Sát thương vùng tròn trên mặt sàn (Đại Chấn, Cầu Lửa, Mưa Tên). OverlapSphereNonAlloc, mỗi Health trúng tối đa 1 lần.
    /// </summary>
    public static class AreaDamage
    {
        private static readonly Collider[] s_buffer = new Collider[64];
        private static readonly HashSet<Health> s_seen = new();
        private static readonly List<Hurtbox> s_targets = new(64);

        public delegate void AreaHitHandler(Hurtbox target, in DamageInfo info, in DamageResult result);

        /// <summary>Tìm các hurtbox còn sống trong bán kính (theo mặt phẳng ngang). Danh sách trả về dùng chung, đọc ngay.</summary>
        public static List<Hurtbox> Query(Vector3 center, float radius, int layerMask, Team excludeTeam)
        {
            s_seen.Clear();
            s_targets.Clear();
            int n = Physics.OverlapSphereNonAlloc(center + Vector3.up * 0.6f, radius + 0.5f, s_buffer, layerMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_buffer[i];
                s_buffer[i] = null;
                if (!c.TryGetComponent(out Hurtbox hb)) continue;
                Health h = hb.Health;
                if (h == null || h.IsDead || h.Team == excludeTeam || !s_seen.Add(h)) continue;
                Vector3 d = h.transform.position - center;
                d.y = 0f;
                if (d.magnitude > radius + 0.4f) continue; // +0,4: bán kính thân mục tiêu
                s_targets.Add(hb);
            }
            return s_targets;
        }

        /// <summary>Gây sát thương cho mọi mục tiêu trong vùng. Trả về số mục tiêu trúng (không bị chặn).</summary>
        public static int Apply(Vector3 center, float radius, in DamageInfo template, int layerMask, AreaHitHandler onHit = null)
        {
            List<Hurtbox> targets = Query(center, radius, layerMask, template.SourceTeam);
            int hits = 0;
            // Sao chép trước khi gây sát thương: callback có thể quét vùng khác.
            Hurtbox[] copy = targets.ToArray();
            foreach (Hurtbox hb in copy)
            {
                DamageInfo info = template;
                Vector3 d = hb.transform.position - center;
                d.y = 0f;
                info.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
                info.HitPoint = hb.transform.position + Vector3.up;
                DamageResult r = hb.ReceiveHit(info);
                if (!r.Blocked) hits++;
                onHit?.Invoke(hb, info, r);
            }
            return hits;
        }
    }
}
