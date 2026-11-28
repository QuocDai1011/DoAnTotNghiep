using System.Collections;
using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Swordsman
{
    /// <summary>Khiên Mũ Nấm (chuột phải, giữ): xem <see cref="MushroomShield"/>. Hồi chiêu 6 s chỉ tính khi khiên vỡ.</summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Swordsman/Mushroom Shield", fileName = "ABL_MushroomShield")]
    public sealed class MushroomShieldAbility : AbilityDefinition
    {
        [SerializeField, Range(0f, 1f)] private float _moveSpeedWhileBlocking = 0.5f;

        private static MushroomShield ShieldOf(AbilityContext ctx)
        {
            if (!ctx.Owner.TryGetComponent(out MushroomShield s)) s = ctx.Owner.AddComponent<MushroomShield>();
            s.BaseDamage = ctx.BaseDamage;
            return s;
        }

        public override bool CanActivate(AbilityContext ctx)
        {
            MushroomShield s = ShieldOf(ctx);
            if (s.Broken) s.Repair(); // đã qua hồi chiêu (AbilityRunner kiểm tra) → khiên mới
            return s.Durability > 0f && IsHeld(ctx, Slot);
        }

        public override IEnumerator Execute(AbilityContext ctx)
        {
            MushroomShield s = ShieldOf(ctx);
            s.Raise();
            ctx.Controller.ActionSpeedMultiplier = _moveSpeedWhileBlocking;
            ctx.Animator?.SetBlocking(true);
            while (IsHeld(ctx, Slot) && !s.Broken && !ctx.Health.IsDead) yield return null;
            Release(ctx, s);
        }

        public override void OnCancelled(AbilityContext ctx) => Release(ctx, ShieldOf(ctx));

        public override bool ShouldStartCooldown(AbilityContext ctx) => ShieldOf(ctx).Broken;

        private static void Release(AbilityContext ctx, MushroomShield s)
        {
            s.Lower();
            ctx.Controller.ActionSpeedMultiplier = 1f;
            ctx.Animator?.SetBlocking(false);
        }
    }
}
