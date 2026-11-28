using System.Collections;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Archer
{
    /// <summary>
    /// Tên Xuyên (chuột phải, giữ để gồng): gồng 0,8 s rồi thả → mũi tên xuyên mọi quái, 300% sát thương.
    /// Thả trước khi gồng đủ thì hủy, không tính hồi chiêu. Hồi chiêu 4 s tính khi bắn.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Archer/Piercing Shot", fileName = "ABL_PiercingShot")]
    public sealed class PiercingShotAbility : AbilityDefinition
    {
        private sealed class State { public bool Fired; }

        /// <summary>Phước lành Tên Tách: mũi tên xuyên trúng tường thì tách thành N mũi bật ngược lại.</summary>
        private sealed class SplitListener : IProjectileListener
        {
            public PiercingShotAbility Ability;
            public AbilityContext Ctx;
            public int Count;

            public void OnProjectileHit(Projectile p, Hurtbox target, in DamageInfo info, in DamageResult r) { }

            public void OnProjectileEnd(Projectile p, Vector3 position, bool hitAnything)
            {
                if (p.HitWall && Count > 0) Ability.SpawnSplit(Ctx, position, p.Direction, p.WallNormal, Count);
            }
        }

        [Header("Phước lành Tên Tách")]
        [SerializeField] private float _splitSpread = 50f;
        [SerializeField] private float _splitRange = 10f;
        [SerializeField] private float _splitDamageMultiplier = 1f;

        [SerializeField] private float _chargeTime = 0.8f;
        [SerializeField] private float _damageMultiplier = 3f;
        [SerializeField] private float _speed = 34f;
        [SerializeField] private float _range = 18f;
        [SerializeField] private float _radius = 0.45f;
        [SerializeField, Range(0f, 1f)] private float _moveSpeedWhileCharging = 0.4f;
        [SerializeField] private Projectile _arrowPrefab;

        public override bool CanActivate(AbilityContext ctx) => IsHeld(ctx, Slot) && ctx.Owner.GetComponent<BowShooter>() != null;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            State st = ctx.GetState<State>(this);
            st.Fired = false;
            var bow = ctx.Owner.GetComponent<BowShooter>();
            ctx.Controller.ActionSpeedMultiplier = _moveSpeedWhileCharging;
            ctx.Animator?.PlayAction("BowDraw", _chargeTime, hold: true);

            float t = 0f;
            bool flashed = false;
            while (IsHeld(ctx, Slot))
            {
                t += Time.deltaTime;
                if (!flashed && t >= _chargeTime) { flashed = true; CameraShake.Shake(0.15f); } // báo đã gồng đủ
                yield return null;
            }
            ctx.Controller.ActionSpeedMultiplier = 1f;
            if (t < _chargeTime) { ctx.Animator?.ReturnToLocomotion(); yield break; }

            Projectile prefab = _arrowPrefab != null ? _arrowPrefab : bow.ArrowPrefab;
            Vector3 dir = ctx.AimDirection;
            ctx.Controller.FaceImmediately(dir);
            ctx.Animator?.PlayAction("Shoot", 0.35f);
            Vector3 origin = ctx.Transform.position + Vector3.up * 1.1f + dir * 0.5f;
            DamageInfo dmg = ctx.MakeDamage(this, _damageMultiplier, 6f);
            Projectile p = PoolService.Spawn(prefab, origin, Quaternion.LookRotation(dir));
            Projectile.LaunchSettings settings = bow.Settings(_speed, _range, _radius, pierce: true);
            settings.Scale = 1.6f;
            int split = Mathf.RoundToInt(ctx.Value(this, AbilityValue.SplitArrowsOnWall, 0f));
            p.Launch(origin, dir, settings, dmg, split > 0 ? new SplitListener { Ability = this, Ctx = ctx, Count = split } : null);
            st.Fired = true;
            CameraShake.Shake(0.4f);
            yield return new WaitForSeconds(0.15f);
        }

        public override bool ShouldStartCooldown(AbilityContext ctx) => ctx.GetState<State>(this).Fired;

        internal void SpawnSplit(AbilityContext ctx, Vector3 position, Vector3 dir, Vector3 normal, int count)
        {
            var bow = ctx.Owner.GetComponent<BowShooter>();
            if (bow == null || bow.ArrowPrefab == null) return;
            normal.y = 0f;
            Vector3 baseDir = normal.sqrMagnitude > 0.01f ? Vector3.Reflect(dir, normal.normalized) : -dir;
            baseDir.y = 0f;
            baseDir.Normalize();
            Vector3 origin = position + baseDir * 0.4f;
            for (int i = 0; i < count; i++)
            {
                float angle = count == 1 ? 0f : Mathf.Lerp(-_splitSpread, _splitSpread, i / (float)(count - 1));
                Vector3 d = Quaternion.Euler(0f, angle, 0f) * baseDir;
                Projectile arrow = PoolService.Spawn(bow.ArrowPrefab, origin, Quaternion.LookRotation(d));
                arrow.Launch(origin, d, bow.Settings(26f, _splitRange, 0.3f, pierce: false), ctx.MakeDamage(this, _splitDamageMultiplier, 2f), null);
            }
        }

        public override void OnCancelled(AbilityContext ctx)
        {
            ctx.Controller.ActionSpeedMultiplier = 1f;
            ctx.Animator?.ReturnToLocomotion();
        }
    }
}
