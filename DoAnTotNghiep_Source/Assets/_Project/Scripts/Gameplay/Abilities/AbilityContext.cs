using System.Collections.Generic;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities
{
    /// <summary>
    /// "Bộ sửa" kỹ năng (TDD mục 4): phước lành (T8) đăng ký vào AbilityContext để thay đổi kỹ năng
    /// mà không sửa code kỹ năng, ví dụ Lao Tới để lại vệt lửa (OnDashEnded).
    /// </summary>
    /// <summary>Các con số của kỹ năng mà phước lành sửa được (kỹ năng hỏi qua <see cref="AbilityContext.Value"/>).</summary>
    public enum AbilityValue : byte
    {
        Radius = 0,               // bán kính vùng (Đại Chấn, bẫy dây leo)
        StunOnHit = 1,            // giây choáng thêm khi trúng (Đại Chấn cấp 2)
        FireTrailBurn = 2,        // Lao Tới để lại vệt lửa: giây đốt cháy (0 = không có vệt)
        SplitArrowsOnWall = 3,    // Tên Xuyên tách thành N mũi khi trúng tường
        TrapDamageMultiplier = 4, // bẫy dây leo gây % sát thương khi trói
        Bounces = 5,              // Cầu Lửa nảy thêm N lần
        BlastDamageMultiplier = 6,// Dịch Chuyển nổ ở điểm đến (% sát thương)
        BlastBurn = 7,            // giây đốt cháy của vụ nổ Dịch Chuyển
    }

    public interface IAbilityModifier
    {
        /// <summary>Sửa một con số của kỹ năng (mặc định giữ nguyên).</summary>
        float ModifyValue(AbilityContext ctx, AbilityDefinition ability, AbilityValue key, float value) => value;
        void OnAbilityStarted(AbilityContext ctx, AbilityDefinition ability) { }
        void OnDashEnded(AbilityContext ctx, AbilityDefinition ability, Vector3 from, Vector3 to) { }
        /// <summary>Sửa mẫu sát thương của kỹ năng/đòn thường trước khi gây ra.</summary>
        void ModifyDamage(AbilityContext ctx, AbilityDefinition ability, ref DamageInfo damage) { }
    }

    /// <summary>
    /// Mọi thứ một kỹ năng cần biết về người dùng nó: nhân vật, chỉ số, năng lượng, animator, input, modifier.
    /// Một context cho mỗi nhân vật (do AbilityRunner tạo), nên AbilityDefinition không cần giữ trạng thái.
    /// </summary>
    public sealed class AbilityContext
    {
        public readonly GameObject Owner;
        public readonly Transform Transform;
        public readonly PlayerController Controller;
        public readonly Health Health;
        public readonly CombatStats Stats;
        public readonly PlayerEnergy Energy;
        public readonly Invulnerability Invulnerability;
        public readonly CharacterAnimator Animator;
        public readonly AbilityRunner Runner;
        public readonly List<IAbilityModifier> Modifiers = new();
        private readonly Dictionary<AbilityDefinition, object> _state = new();

        /// <summary>Trạng thái riêng của một kỹ năng cho nhân vật này (SO không được giữ trạng thái).</summary>
        public T GetState<T>(AbilityDefinition ability) where T : class, new()
        {
            if (!_state.TryGetValue(ability, out object s) || s is not T)
            {
                s = new T();
                _state[ability] = s;
            }
            return (T)s;
        }

        /// <summary>Sát thương đòn thường của lớp (Kiếm Sĩ 18, Cung Thủ 12, Pháp Sư 10); kỹ năng tính theo % của số này.</summary>
        public float BaseDamage = 18f;

        public AbilityContext(AbilityRunner runner)
        {
            Runner = runner;
            Owner = runner.gameObject;
            Transform = runner.transform;
            Controller = runner.GetComponent<PlayerController>();
            Health = runner.GetComponent<Health>();
            Stats = runner.GetComponent<CombatStats>();
            Energy = runner.GetComponent<PlayerEnergy>();
            Invulnerability = runner.GetComponent<Invulnerability>();
            Animator = runner.GetComponent<CharacterAnimator>();
        }

        public PlayerInputData Input => Controller != null ? Controller.CurrentInput : default;
        public Team Team => Health != null ? Health.Team : Team.Player;
        public int EnemyHurtboxMask => Team == Team.Player ? PhysicsLayers.EnemyHurtboxMask : PhysicsLayers.PlayerHurtboxMask;

        /// <summary>Hướng ngắm phẳng (mặc định: hướng mặt).</summary>
        public Vector3 AimDirection
        {
            get
            {
                Vector3 a = Input.AimWorld;
                return a.sqrMagnitude > 0.0001f ? a.normalized : Transform.forward;
            }
        }

        /// <summary>Hướng chạy (đứng yên thì hướng ngắm).</summary>
        public Vector3 MoveOrAimDirection
        {
            get
            {
                PlayerInputData i = Input;
                return i.Move.sqrMagnitude > 0.01f ? i.MoveWorld.normalized : AimDirection;
            }
        }

        /// <summary>Mẫu sát thương = <see cref="BaseDamage"/> × hệ số; đã gieo chí mạng và qua các modifier.</summary>
        public DamageInfo MakeDamage(AbilityDefinition ability, float multiplier, float knockback = 0f, DamageType type = DamageType.Physical)
        {
            DamageInfo d = Stats != null
                ? Stats.CreateDamage(BaseDamage * multiplier, knockback, type)
                : new DamageInfo { Source = Owner, SourceTeam = Team, BaseDamage = BaseDamage * multiplier, CritMultiplier = 1f, Knockback = knockback, Type = type };
            for (int i = 0; i < Modifiers.Count; i++) Modifiers[i].ModifyDamage(this, ability, ref d);
            return d;
        }

        /// <summary>Con số của kỹ năng sau khi qua mọi phước lành.</summary>
        public float Value(AbilityDefinition ability, AbilityValue key, float baseValue)
        {
            float v = baseValue;
            for (int i = 0; i < Modifiers.Count; i++) v = Modifiers[i].ModifyValue(this, ability, key, v);
            return v;
        }

        internal void NotifyStarted(AbilityDefinition a)
        {
            for (int i = 0; i < Modifiers.Count; i++) Modifiers[i].OnAbilityStarted(this, a);
        }

        public void NotifyDashEnded(AbilityDefinition a, Vector3 from, Vector3 to)
        {
            for (int i = 0; i < Modifiers.Count; i++) Modifiers[i].OnDashEnded(this, a, from, to);
        }
    }
}
