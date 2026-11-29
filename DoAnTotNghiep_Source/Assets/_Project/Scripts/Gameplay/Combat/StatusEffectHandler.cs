using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    public enum StatusType : byte
    {
        Burn = 0,   // Cháy: 4 sát thương mỗi 0,5 s, làm mới thời gian
        Poison = 1, // Độc: 2% máu tối đa mỗi giây mỗi tầng, tối đa 3 tầng, 4 s, thêm tầng thì làm mới
        Slow = 2,   // Chậm: giảm tốc độ theo %, lấy giá trị lớn nhất (1 = trói chân)
        Stun = 3,   // Choáng: không hành động, không cộng dồn, sau đó miễn choáng 2 s
        Taunt = 4,  // Khiêu khích: quái buộc nhắm người gây hiệu ứng, làm mới
    }

    /// <summary>Đối tượng bị choáng được (EnemyBrain tự xử lý miễn choáng 2 s).</summary>
    public interface IStunnable
    {
        bool ApplyStun(float duration);
    }

    /// <summary>Đối tượng bị khiêu khích được (Perception của quái).</summary>
    public interface ITauntable
    {
        void Taunt(Health taunter, float duration);
    }

    /// <summary>
    /// Hiệu ứng trạng thái (TDD mục 4): danh sách dữ liệu thuần (struct, không tạo GameObject),
    /// cập nhật trong một vòng Update duy nhất. Sát thương theo thời gian mang cờ NoHitReaction
    /// (không nháy trắng, không bật lùi).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StatusEffectHandler : MonoBehaviour
    {
        public const float BurnTickDamage = 4f;
        public const float BurnTickInterval = 0.5f;
        public const float PoisonPercentPerSecond = 0.02f;
        public const int PoisonMaxStacks = 3;
        public const float PoisonDuration = 4f;
        public const float PoisonTickInterval = 0.5f;

        private struct Effect
        {
            public StatusType Type;
            public float Remaining;
            public float TickTimer;
            public int Stacks;
            public float Magnitude;
            public GameObject Source;
        }

        private readonly List<Effect> _effects = new(4);
        private Health _health;
        private IStunnable _stunnable;
        private ITauntable _tauntable;

        public float SpeedMultiplier { get; private set; } = 1f;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stunnable = GetComponent<IStunnable>();
            _tauntable = GetComponent<ITauntable>();
        }

        public void Clear()
        {
            _effects.Clear();
            SpeedMultiplier = 1f;
        }

        public bool Has(StatusType type) => IndexOf(type) >= 0;

        public int StacksOf(StatusType type)
        {
            int i = IndexOf(type);
            return i >= 0 ? _effects[i].Stacks : 0;
        }

        public float RemainingOf(StatusType type)
        {
            int i = IndexOf(type);
            return i >= 0 ? _effects[i].Remaining : 0f;
        }

        /// <summary>Áp hiệu ứng. <paramref name="magnitude"/>: tỉ lệ chậm (0..1) cho Slow, bỏ qua với loại khác.</summary>
        public void Apply(StatusType type, float duration, GameObject source = null, float magnitude = 0f)
        {
            if (duration <= 0f || (_health != null && _health.IsDead)) return;
            // Co-op: hiệu ứng lên quái ở máy không phải Master được chuyển cho Master (quái chỉ mô phỏng ở đó).
            if (NetGate.Current != null && NetGate.Current.InterceptStatus(this, type, duration, source, magnitude)) return;

            switch (type)
            {
                case StatusType.Stun:
                    _stunnable?.ApplyStun(duration); // không cộng dồn + miễn choáng do EnemyBrain giữ
                    return;
                case StatusType.Taunt:
                    if (_tauntable != null && source != null && source.TryGetComponent(out Health taunter))
                        _tauntable.Taunt(taunter, duration);
                    return;
            }

            int i = IndexOf(type);
            if (i < 0)
            {
                _effects.Add(new Effect
                {
                    Type = type,
                    Remaining = type == StatusType.Poison ? PoisonDuration : duration,
                    Stacks = 1,
                    Magnitude = Mathf.Clamp01(magnitude),
                    Source = source,
                    TickTimer = 0f,
                });
            }
            else
            {
                Effect e = _effects[i];
                switch (type)
                {
                    case StatusType.Burn:
                        e.Remaining = Mathf.Max(e.Remaining, duration); // làm mới thời gian
                        break;
                    case StatusType.Poison:
                        e.Stacks = Mathf.Min(PoisonMaxStacks, e.Stacks + 1);
                        e.Remaining = PoisonDuration; // thêm tầng thì làm mới cả chồng
                        break;
                    case StatusType.Slow:
                        // Lấy giá trị lớn nhất: hiệu ứng mạnh hơn (hoặc bằng) thì ghi đè và làm mới; yếu hơn thì bỏ qua.
                        if (magnitude >= e.Magnitude) { e.Magnitude = Mathf.Clamp01(magnitude); e.Remaining = Mathf.Max(e.Remaining, duration); }
                        break;
                }
                e.Source = source != null ? source : e.Source;
                _effects[i] = e;
            }
            RecomputeSpeed();
        }

        private void Update() => Tick(Time.deltaTime);

        /// <summary>Một vòng cập nhật cho mọi hiệu ứng (public để test EditMode).</summary>
        public void Tick(float dt)
        {
            if (_effects.Count == 0 || dt <= 0f) return;
            bool changed = false;
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                Effect e = _effects[i];
                e.Remaining -= dt;
                e.TickTimer += dt;

                if (e.Type == StatusType.Burn && e.TickTimer >= BurnTickInterval)
                {
                    e.TickTimer -= BurnTickInterval;
                    Damage(BurnTickDamage, DamageType.Fire, e.Source);
                }
                else if (e.Type == StatusType.Poison && e.TickTimer >= PoisonTickInterval)
                {
                    e.TickTimer -= PoisonTickInterval;
                    float perTick = (_health != null ? _health.Max : 0) * PoisonPercentPerSecond * PoisonTickInterval * e.Stacks;
                    Damage(perTick, DamageType.Poison, e.Source);
                }

                if (e.Remaining <= 0f || (_health != null && _health.IsDead))
                {
                    _effects.RemoveAt(i);
                    changed = true;
                }
                else _effects[i] = e;
            }
            if (changed) RecomputeSpeed();
        }

        private void Damage(float amount, DamageType type, GameObject source)
        {
            if (_health == null || amount <= 0f) return;
            DamageInfo info = DamageInfo.Simple(amount, source != null && source.TryGetComponent(out Health h) ? h.Team : Team.Neutral, source);
            info.Type = type;
            info.Flags = DamageFlags.NoHitReaction | DamageFlags.IgnoreInvulnerability;
            info.HitPoint = transform.position + Vector3.up;
            _health.ApplyDamage(info);
        }

        private void RecomputeSpeed()
        {
            float slow = 0f;
            foreach (Effect e in _effects) if (e.Type == StatusType.Slow) slow = Mathf.Max(slow, e.Magnitude);
            SpeedMultiplier = 1f - slow;
        }

        private int IndexOf(StatusType type)
        {
            for (int i = 0; i < _effects.Count; i++) if (_effects[i].Type == type) return i;
            return -1;
        }

        private void OnDisable() => Clear();
    }
}
