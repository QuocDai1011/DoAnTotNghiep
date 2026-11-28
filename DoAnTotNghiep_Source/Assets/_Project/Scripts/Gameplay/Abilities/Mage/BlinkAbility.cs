using System.Collections;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Mage
{
    /// <summary>
    /// Dịch Chuyển (Space): dịch chuyển tức thời 6 m theo hướng chạy (đứng yên: hướng ngắm), không xuyên tường;
    /// để lại vùng làm chậm 40% trong 2 s ở chỗ cũ. Hồi chiêu 4 s, 0,2 s bất tử.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Mage/Blink", fileName = "ABL_Blink")]
    public sealed class BlinkAbility : AbilityDefinition
    {
        [SerializeField] private float _distance = 6f;
        [SerializeField] private float _bodyRadius = 0.45f;
        [SerializeField] private EffectZone _slowZonePrefab;
        [SerializeField] private float _slowRadius = 1.5f;
        [SerializeField] private float _slowDuration = 2f;
        [SerializeField, Range(0f, 1f)] private float _slow = 0.4f;
        [SerializeField] private GameObject _vfx;
        [Header("Phước lành Dịch Chuyển Nổ")]
        [SerializeField] private float _blastRadius = 1.5f;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            Vector3 from = ctx.Transform.position;
            Vector3 dir = ctx.MoveOrAimDirection;
            float dist = _distance;
            Vector3 eye = from + Vector3.up * 0.9f;
            if (Physics.SphereCast(eye, _bodyRadius, dir, out RaycastHit hit, _distance, 1 << PhysicsLayers.Environment, QueryTriggerInteraction.Ignore))
                dist = Mathf.Max(0f, hit.distance - 0.1f);
            Vector3 to = from + dir * dist;

            if (_vfx != null) PooledVfx.Play(_vfx, from + Vector3.up * 0.6f);
            EffectZone.Spawn(_slowZonePrefab, from, new EffectZone.Settings
            {
                Radius = _slowRadius, Lifetime = _slowDuration, TickInterval = 0.25f,
                HasStatus = true, Status = StatusType.Slow, StatusDuration = 0.4f, StatusMagnitude = _slow,
                Color = new Color(0.55f, 0.6f, 1f, 0.4f),
            }, ctx.Owner, ctx.Team);

            ctx.Controller.Teleport(to);
            if (_vfx != null) PooledVfx.Play(_vfx, to + Vector3.up * 0.6f);
            ctx.NotifyDashEnded(this, from, to);

            float blast = ctx.Value(this, AbilityValue.BlastDamageMultiplier, 0f);
            if (blast > 0f)
            {
                float burn = ctx.Value(this, AbilityValue.BlastBurn, 0f);
                AreaDamage.Apply(to, _blastRadius, ctx.MakeDamage(this, blast, 6f, DamageType.Fire), ctx.EnemyHurtboxMask,
                    (Hurtbox hb, in DamageInfo info, in DamageResult r) =>
                    {
                        if (burn > 0f && hb.Health.TryGetComponent(out StatusEffectHandler st)) st.Apply(StatusType.Burn, burn, ctx.Owner);
                    });
                CameraShake.Shake(0.4f);
            }
            yield return null;
        }
    }
}
