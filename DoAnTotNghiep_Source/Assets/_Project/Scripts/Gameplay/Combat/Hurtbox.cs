using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Vùng nhận sát thương (TDD mục 4): một collider trigger, trỏ về <see cref="Health"/> của chủ.
    /// Đây là cửa vào duy nhất của sát thương từ Hitbox/đạn, nên tầng mạng (T17) chỉ cần
    /// chặn ở đây để chuyển đòn đánh tới máy giữ quyền của mục tiêu.
    /// Layer: PlayerHurtbox hoặc EnemyHurtbox.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public sealed class Hurtbox : MonoBehaviour
    {
        [SerializeField] private Health _health;

        private Knockback _knockback;

        public Health Health => _health;
        public Team Team => _health != null ? _health.Team : Team.Neutral;

        private void Awake()
        {
            if (_health == null) _health = GetComponentInParent<Health>();
            if (_health != null) _knockback = _health.GetComponent<Knockback>();
            GetComponent<Collider>().isTrigger = true;
        }

        /// <summary>Trỏ hurtbox về một Health khác (slime con của Vua Slime dùng chung thanh máu boss).</summary>
        public void SetHealth(Health health)
        {
            _health = health;
            _knockback = health != null ? health.GetComponent<Knockback>() : null;
        }

        public DamageResult ReceiveHit(in DamageInfo info)
        {
            if (_health == null) return new DamageResult { Blocked = true };
            DamageResult result = _health.ApplyDamage(info);
            if (!result.Blocked && !info.Has(DamageFlags.NoHitReaction) && info.Knockback > 0f && _knockback != null)
                _knockback.Apply(info.Direction, info.Knockback);
            return result;
        }
    }
}
