using System.Collections;
using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Swordsman
{
    /// <summary>Đại Chấn (Q, 100 Nộ): đập đất, 250% sát thương vùng đường kính 4 m, khiêu khích quái 4 s.</summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Swordsman/Ground Slam", fileName = "ABL_GroundSlam")]
    public sealed class GroundSlamAbility : AbilityDefinition
    {
        [SerializeField] private float _windup = 0.35f;
        [SerializeField] private float _recovery = 0.3f;
        [Tooltip("Bán kính (m). GDD: vùng 4 m = đường kính.")]
        [SerializeField] private float _radius = 2f;
        [SerializeField] private float _damageMultiplier = 2.5f;
        [SerializeField] private float _knockback = 9f;
        [SerializeField] private float _tauntDuration = 4f;
        [SerializeField] private GameObject _impactVfx;
        [SerializeField] private EffectZone _shockwaveZone;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            ctx.Controller.MovementLocked = true;
            ctx.Controller.FaceImmediately(ctx.AimDirection);
            ctx.Animator?.PlayAction("Slam", _windup + _recovery);
            yield return new WaitForSeconds(_windup);

            Vector3 center = ctx.Transform.position + ctx.Transform.forward * 0.6f;
            DamageInfo dmg = ctx.MakeDamage(this, _damageMultiplier, _knockback);
            float radius = ctx.Value(this, AbilityValue.Radius, _radius);       // phước lành Chấn Động Lan
            float stun = ctx.Value(this, AbilityValue.StunOnHit, 0f);
            int hits = AreaDamage.Apply(center, radius, dmg, ctx.EnemyHurtboxMask, (Hurtbox hb, in DamageInfo info, in DamageResult r) =>
            {
                if (!hb.Health.TryGetComponent(out StatusEffectHandler st)) return;
                st.Apply(StatusType.Taunt, _tauntDuration, ctx.Owner);
                if (stun > 0f) st.Apply(StatusType.Stun, stun, ctx.Owner);
            });
            CameraShake.Shake(1f);
            if (hits > 0) HitStop.Trigger(0.1f);
            if (_impactVfx != null) PooledVfx.Play(_impactVfx, center);
            if (_shockwaveZone != null)
                EffectZone.Spawn(_shockwaveZone, center, new EffectZone.Settings
                {
                    Radius = radius, Lifetime = 0.35f, TickInterval = 10f, Color = new Color(0.9f, 0.7f, 0.3f, 0.45f),
                }, ctx.Owner, ctx.Team);

            yield return new WaitForSeconds(_recovery);
            ctx.Controller.MovementLocked = false;
        }

        public override void OnCancelled(AbilityContext ctx) => ctx.Controller.MovementLocked = false;
    }
}
