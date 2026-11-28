using System.Collections;
using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Swordsman
{
    /// <summary>Lao Tới (Space): lướt 5 m, quái va phải bị choáng 0,5 s. 0,2 s bất tử (AbilityRunner cấp).</summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Swordsman/Lunge", fileName = "ABL_Lunge")]
    public sealed class LungeAbility : AbilityDefinition
    {
        [SerializeField] private float _distance = 5f;
        [SerializeField] private float _duration = 0.18f;
        [SerializeField] private float _stun = 0.5f;
        [SerializeField] private float _contactRadius = 1.1f;
        [Header("Phước lành Vệt Lửa")]
        [SerializeField] private EffectZone _fireTrailZone;
        [SerializeField] private float _fireTrailLifetime = 2f;
        [SerializeField] private float _fireTrailSpacing = 1.2f;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            Vector3 from = ctx.Transform.position;
            if (!ctx.Controller.StartDash(ctx.MoveOrAimDirection, _distance, _duration)) yield break;
            var stunned = new HashSet<Health>();
            while (ctx.Controller.IsDashing)
            {
                foreach (Hurtbox hb in AreaDamage.Query(ctx.Transform.position, _contactRadius, ctx.EnemyHurtboxMask, ctx.Team))
                {
                    if (!stunned.Add(hb.Health)) continue;
                    if (hb.Health.TryGetComponent(out StatusEffectHandler st)) st.Apply(StatusType.Stun, _stun, ctx.Owner);
                }
                yield return null;
            }
            ctx.NotifyDashEnded(this, from, ctx.Transform.position);

            float burn = ctx.Value(this, AbilityValue.FireTrailBurn, 0f);
            if (burn > 0f && _fireTrailZone != null) SpawnFireTrail(ctx, from, ctx.Transform.position, burn);
        }

        private void SpawnFireTrail(AbilityContext ctx, Vector3 from, Vector3 to, float burn)
        {
            Vector3 d = to - from;
            d.y = 0f;
            int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / _fireTrailSpacing));
            for (int i = 0; i <= n; i++)
            {
                EffectZone.Spawn(_fireTrailZone, Vector3.Lerp(from, to, i / (float)n), new EffectZone.Settings
                {
                    Radius = 0.8f, Lifetime = _fireTrailLifetime, TickInterval = 0.25f,
                    HasStatus = true, Status = StatusType.Burn, StatusDuration = burn,
                    Color = new Color(1f, 0.45f, 0.1f, 0.45f),
                }, ctx.Owner, ctx.Team);
            }
        }
    }
}
