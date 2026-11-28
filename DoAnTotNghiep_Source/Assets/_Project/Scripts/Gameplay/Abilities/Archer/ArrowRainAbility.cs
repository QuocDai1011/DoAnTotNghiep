using System.Collections;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Archer
{
    /// <summary>
    /// Mưa Tên (Q, 100 Tập Trung): vùng đường kính 5 m tại điểm ngắm (tối đa 14 m) trong 4 s, mỗi 0,25 s gây 40% sát thương.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Archer/Arrow Rain", fileName = "ABL_ArrowRain")]
    public sealed class ArrowRainAbility : AbilityDefinition
    {
        [SerializeField] private EffectZone _zonePrefab;
        [SerializeField] private float _radius = 2.5f;
        [SerializeField] private float _duration = 4f;
        [SerializeField] private float _tickInterval = 0.25f;
        [SerializeField] private float _damageMultiplier = 0.4f;
        [SerializeField] private float _maxCastRange = 14f;
        [SerializeField] private float _castTime = 0.3f;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            Vector3 self = ctx.Transform.position;
            Vector3 target = ctx.Input.AimPoint;
            Vector3 d = target - self;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) target = self + ctx.AimDirection * 6f;
            else if (d.magnitude > _maxCastRange) target = self + d.normalized * _maxCastRange;
            target.y = self.y;

            ctx.Controller.FaceImmediately(target - self);
            ctx.Animator?.PlayAction("ShootUp", _castTime + 0.2f);
            yield return new WaitForSeconds(_castTime);

            DamageInfo tick = ctx.MakeDamage(this, _damageMultiplier);
            tick.Flags |= DamageFlags.NoHitReaction;
            EffectZone.Spawn(_zonePrefab, target, new EffectZone.Settings
            {
                Radius = _radius, Lifetime = _duration, TickInterval = _tickInterval, Damage = tick,
                Color = new Color(0.95f, 0.85f, 0.35f, 0.35f),
            }, ctx.Owner, ctx.Team);
        }
    }
}
