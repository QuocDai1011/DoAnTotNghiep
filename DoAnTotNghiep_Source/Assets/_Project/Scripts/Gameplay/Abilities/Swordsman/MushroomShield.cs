using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Swordsman
{
    /// <summary>
    /// Khiên Mũ Nấm của Kiếm Sĩ (GDD mục 4, chốt T7):
    /// - Giơ khiên: chặn 70% sát thương phía trước (vòng cung 140°). Khiên có 60 độ bền, mất đúng bằng phần đã chặn;
    ///   về 0 thì vỡ (hồi chiêu 6 s). Hạ khiên trước khi vỡ: độ bền hồi 15/s.
    /// - Đỡ đúng lúc (0,2 s đầu): chặn 100%, không mất độ bền; quái cận chiến bị choáng 1 s và nhận 100% sát thương
    ///   đòn thường của Kiếm Sĩ; đạn bị hủy. Có hit-stop + rung camera.
    /// Là một <see cref="IDamageReducer"/> nên Health tự lấy giá trị giảm lớn nhất (quyết định 9).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MushroomShield : MonoBehaviour, IDamageReducer
    {
        [SerializeField, Range(0f, 1f)] private float _reduction = 0.7f;
        [SerializeField] private float _frontArc = 140f;
        [SerializeField] private float _maxDurability = 60f;
        [SerializeField] private float _regenPerSecond = 15f;
        [SerializeField] private float _parryWindow = 0.2f;
        [SerializeField] private float _parryStun = 1f;
        [SerializeField] private float _parryDamageMultiplier = 1f;
        [SerializeField] private float _parryCounterRange = 3.5f;
        [SerializeField] private GameObject _parryVfx;

        private Health _health;
        private CombatStats _stats;
        private float _raisedAt;
        private bool _lastHitShielded;

        public bool Raised { get; private set; }
        public bool Broken { get; private set; }
        public float Durability { get; private set; }
        public float MaxDurability => _maxDurability;
        public int ParryCount { get; private set; }
        public bool InParryWindow => Raised && Time.time - _raisedAt <= _parryWindow;
        /// <summary>Sát thương đòn thường của lớp (để tính đòn phản).</summary>
        public float BaseDamage { get; set; } = 18f;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stats = GetComponent<CombatStats>();
            Durability = _maxDurability;
        }

        private void OnEnable()
        {
            _health.AddReducer(this);
            _health.Damaged += OnDamaged;
            _health.Parried += OnParried;
        }

        private void OnDisable()
        {
            _health.RemoveReducer(this);
            _health.Damaged -= OnDamaged;
            _health.Parried -= OnParried;
            Raised = false;
        }

        public void Raise()
        {
            Raised = true;
            _raisedAt = Time.time;
        }

        public void Lower() => Raised = false;

        /// <summary>Hết hồi chiêu sau khi vỡ: khiên mới, đầy độ bền.</summary>
        public void Repair()
        {
            Broken = false;
            Durability = _maxDurability;
        }

        public float GetReduction(in DamageInfo info)
        {
            _lastHitShielded = false;
            if (!Raised || Broken) return 0f;
            Vector3 incoming = -info.Direction; // từ mục tiêu nhìn về phía kẻ đánh
            incoming.y = 0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (incoming.sqrMagnitude > 0.0001f && Vector3.Angle(fwd, incoming) > _frontArc * 0.5f) return 0f; // đánh sau lưng
            if (InParryWindow) return 1f;
            _lastHitShielded = true;
            return _reduction;
        }

        private void OnDamaged(Health h, in DamageInfo info, in DamageResult result)
        {
            if (!_lastHitShielded) return;
            _lastHitShielded = false;
            // Phần đã chặn = sát thương thực nhận × 0,7 / 0,3.
            float blocked = result.Amount * _reduction / Mathf.Max(0.01f, 1f - _reduction);
            Durability -= blocked;
            if (Durability <= 0f)
            {
                Durability = 0f;
                Broken = true;
                Raised = false;
                CameraShake.Shake(0.6f);
            }
        }

        private void OnParried(Health h, DamageInfo info)
        {
            ParryCount++;
            HitStop.Trigger(0.08f);
            CameraShake.Shake(0.5f);
            if (_parryVfx != null) PooledVfx.Play(_parryVfx, transform.position + transform.forward * 0.8f + Vector3.up);

            GameObject attacker = info.Source;
            if (attacker == null || !attacker.TryGetComponent(out Health enemy) || enemy.IsDead || enemy.Team == _health.Team) return;
            Vector3 d = attacker.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude > _parryCounterRange) return; // đạn từ xa: chỉ hủy đạn, không phản

            if (attacker.TryGetComponent(out StatusEffectHandler status)) status.Apply(StatusType.Stun, _parryStun, gameObject);
            Hurtbox hurtbox = attacker.GetComponentInChildren<Hurtbox>();
            if (hurtbox == null) return;
            DamageInfo counter = _stats != null ? _stats.CreateDamage(BaseDamage * _parryDamageMultiplier, 6f)
                : DamageInfo.Simple(BaseDamage * _parryDamageMultiplier, _health.Team, gameObject);
            counter.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
            counter.HitPoint = attacker.transform.position + Vector3.up;
            hurtbox.ReceiveHit(counter);
        }

        private void Update()
        {
            if (!Raised && !Broken && Durability < _maxDurability)
                Durability = Mathf.Min(_maxDurability, Durability + _regenPerSecond * Time.deltaTime);
        }
    }
}
