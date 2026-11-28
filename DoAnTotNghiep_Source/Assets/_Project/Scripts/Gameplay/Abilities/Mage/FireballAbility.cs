using System.Collections;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Mage
{
    /// <summary>
    /// Cầu Lửa Nấm (chuột phải, 25 Mana): ném cầu lửa tới điểm ngắm (tối đa 10 m), nổ khi chạm quái/tường
    /// hoặc tới nơi: vùng đường kính 3 m, 180% sát thương, đốt cháy 3 s.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Mage/Fireball", fileName = "ABL_Fireball")]
    public sealed class FireballAbility : AbilityDefinition
    {
        /// <summary>Mỗi quả cầu một listener (có thể nhiều quả cùng bay khi nảy).</summary>
        private sealed class Listener : IProjectileListener
        {
            public FireballAbility Ability;
            public AbilityContext Ctx;
            public DamageInfo Explosion;
            public int BouncesLeft;

            public void OnProjectileHit(Projectile p, Hurtbox target, in DamageInfo info, in DamageResult r) { }

            public void OnProjectileEnd(Projectile p, Vector3 position, bool hitAnything)
            {
                Ability.Explode(Ctx, position, Explosion);
                if (BouncesLeft <= 0) return;
                // Phước lành Cầu Nảy: nảy tiếp theo hướng cũ (chạm tường thì bật ngược lại).
                Vector3 dir = p.Direction;
                if (p.HitWall && p.WallNormal.sqrMagnitude > 0.01f) dir = Vector3.Reflect(dir, p.WallNormal);
                dir.y = 0f;
                dir.Normalize();
                // Xuất phát cách điểm nổ 1,2 m để không chạm lại ngay quái vừa trúng.
                Ability.Launch(Ctx, position + dir * 1.2f + Vector3.up * 0.1f, dir, Ability._bounceRange, Explosion, BouncesLeft - 1);
            }
        }

        [SerializeField] private Projectile _fireballPrefab;
        [SerializeField] private float _castTime = 0.25f;
        [SerializeField] private float _speed = 16f;
        [SerializeField] private float _maxRange = 10f;
        [SerializeField] private float _radius = 1.5f;
        [SerializeField] private float _damageMultiplier = 1.8f;
        [SerializeField] private float _burnDuration = 3f;
        [SerializeField] private GameObject _explosionVfx;
        [SerializeField] private EffectZone _flashZone;
        [Tooltip("Phước lành Cầu Nảy: mỗi lần nảy bay thêm chừng này mét.")]
        [SerializeField] private float _bounceRange = 5f;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            Vector3 self = ctx.Transform.position;
            Vector3 to = ctx.Input.AimPoint - self;
            to.y = 0f;
            float range = to.sqrMagnitude > 0.25f ? Mathf.Min(to.magnitude, _maxRange) : _maxRange;
            Vector3 dir = to.sqrMagnitude > 0.0001f ? to.normalized : ctx.AimDirection;

            ctx.Controller.FaceImmediately(dir);
            ctx.Animator?.PlayAction("Cast", _castTime + 0.2f);
            yield return new WaitForSeconds(_castTime);

            Vector3 origin = self + Vector3.up * 1.2f + dir * 0.6f;
            DamageInfo explosion = ctx.MakeDamage(this, _damageMultiplier, 5f, DamageType.Fire);
            int bounces = Mathf.RoundToInt(ctx.Value(this, AbilityValue.Bounces, 0f));
            Launch(ctx, origin, dir, range, explosion, bounces);
        }

        private void Launch(AbilityContext ctx, Vector3 origin, Vector3 dir, float range, in DamageInfo explosion, int bounces)
        {
            dir.y = 0f;
            var listener = new Listener { Ability = this, Ctx = ctx, Explosion = explosion, BouncesLeft = bounces };
            Projectile p = PoolService.Spawn(_fireballPrefab, origin, Quaternion.LookRotation(dir));
            DamageInfo contact = explosion;
            contact.BaseDamage = 0f; // chạm quái chỉ để kích nổ (Health bỏ qua đòn 0); sát thương chính là vụ nổ
            p.Launch(origin, dir, new Projectile.LaunchSettings
            {
                Speed = _speed, Range = range, Radius = 0.4f, TargetMask = ctx.EnemyHurtboxMask, ReachBelow = 1.1f,
            }, contact, listener);
        }

        internal void Explode(AbilityContext ctx, Vector3 position, in DamageInfo damage)
        {
            Vector3 ground = new(position.x, ctx.Transform.position.y, position.z);
            float burn = _burnDuration;
            AreaDamage.Apply(ground, _radius, damage, ctx.EnemyHurtboxMask, (Hurtbox hb, in DamageInfo info, in DamageResult r) =>
            {
                if (hb.Health.TryGetComponent(out StatusEffectHandler st)) st.Apply(StatusType.Burn, burn, ctx.Owner);
            });
            CameraShake.Shake(0.5f);
            if (_explosionVfx != null) PooledVfx.Play(_explosionVfx, ground + Vector3.up * 0.5f);
            if (_flashZone != null)
                EffectZone.Spawn(_flashZone, ground, new EffectZone.Settings
                {
                    Radius = _radius, Lifetime = 0.35f, TickInterval = 10f, Color = new Color(1f, 0.45f, 0.1f, 0.55f),
                }, ctx.Owner, ctx.Team);
        }
    }
}
