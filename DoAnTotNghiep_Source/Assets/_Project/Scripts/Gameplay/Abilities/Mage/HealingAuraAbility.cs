using System.Collections;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Mage
{
    /// <summary>
    /// Vòng Sáng Chữa Lành (Q, 100 Mana, hồi chiêu 20 s): vùng đường kính 6 m tại chỗ đứng trong 5 s;
    /// đồng đội (kể cả bản thân) hồi 6% máu/giây, quái bị chậm 30%.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Abilities/Mage/Healing Aura", fileName = "ABL_HealingAura")]
    public sealed class HealingAuraAbility : AbilityDefinition
    {
        [SerializeField] private EffectZone _zonePrefab;
        [SerializeField] private float _radius = 3f;
        [SerializeField] private float _duration = 5f;
        [SerializeField] private float _healPercentPerSecond = 0.06f;
        [SerializeField] private float _tickInterval = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _slow = 0.3f;
        [SerializeField] private float _castTime = 0.35f;

        public override IEnumerator Execute(AbilityContext ctx)
        {
            ctx.Controller.MovementLocked = true;
            ctx.Animator?.PlayAction("Raise", _castTime + 0.25f);
            yield return new WaitForSeconds(_castTime);
            ctx.Controller.MovementLocked = false;

            EffectZone.Spawn(_zonePrefab, ctx.Transform.position, new EffectZone.Settings
            {
                Radius = _radius, Lifetime = _duration, TickInterval = _tickInterval,
                HealPercentPerTick = _healPercentPerSecond * _tickInterval,
                HasStatus = true, Status = StatusType.Slow, StatusDuration = _tickInterval + 0.1f, StatusMagnitude = _slow,
                Color = new Color(0.5f, 1f, 0.6f, 0.35f),
            }, ctx.Owner, ctx.Team);
        }

        public override void OnCancelled(AbilityContext ctx) => ctx.Controller.MovementLocked = false;
    }
}
