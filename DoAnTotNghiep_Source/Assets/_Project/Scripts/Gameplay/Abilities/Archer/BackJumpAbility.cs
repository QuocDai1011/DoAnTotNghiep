using System.Collections;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Archer
{
    /// <summary>
    /// Nhảy Lùi (Space): nhảy ngược hướng ngắm 5 m, để lại bẫy dây leo ở chỗ cũ, quái bước vào bị trói chân 1,5 s
    /// (Chậm 100%, mỗi quái 1 lần). Hồi chiêu 4 s, 0,2 s bất tử.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Archer/Back Jump", fileName = "ABL_BackJump")]
    public sealed class BackJumpAbility : AbilityDefinition
    {
        [SerializeField] private float _distance = 5f;
        [SerializeField] private float _duration = 0.25f;
        [SerializeField] private EffectZone _trapPrefab;
        [SerializeField] private float _trapRadius = 1.2f;
        [SerializeField] private float _trapLifetime = 4f;
        [SerializeField] private float _rootDuration = 1.5f;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            Vector3 from = ctx.Transform.position;
            Vector3 aim = ctx.AimDirection;
            if (!ctx.Controller.StartDash(-aim, _distance, _duration)) yield break;
            ctx.Controller.FaceImmediately(aim); // vẫn nhìn về phía quái khi nhảy lùi
            ctx.Animator?.PlayAction("DodgeBack", _duration * 1.6f);

            float trapDamage = ctx.Value(this, AbilityValue.TrapDamageMultiplier, 0f); // phước lành Bẫy Gai
            DamageInfo thorn = trapDamage > 0f ? ctx.MakeDamage(this, trapDamage) : default;
            EffectZone.Spawn(_trapPrefab, from, new EffectZone.Settings
            {
                Radius = ctx.Value(this, AbilityValue.Radius, _trapRadius), Lifetime = _trapLifetime, TickInterval = 0.1f, OncePerTarget = true,
                Damage = thorn,
                HasStatus = true, Status = StatusType.Slow, StatusDuration = _rootDuration, StatusMagnitude = 1f,
                Color = new Color(0.35f, 0.75f, 0.25f, 0.5f),
            }, ctx.Owner, ctx.Team);

            while (ctx.Controller.IsDashing)
            {
                ctx.Controller.FaceImmediately(aim);
                yield return null;
            }
            ctx.NotifyDashEnded(this, from, ctx.Transform.position);
        }
    }
}
