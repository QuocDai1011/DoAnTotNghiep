using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Stats;
using UnityEngine;

namespace MushroomHollow.Gameplay.Items
{
    /// <summary>
    /// Phần "kích hoạt" của vật phẩm, đọc chỉ số đã cộng dồn trong <see cref="PlayerStats"/>:
    /// - Mắt Bão: đòn đánh có cơ hội phóng sét sang 2 quái gần (60% sát thương đòn gốc, tầm 5 m).
    /// - Bào Tử Lửa: đòn thường có cơ hội đốt cháy 2 s.
    /// - Giọt Sương Ma Thuật: hồi máu mỗi lần hạ quái.
    /// - Vỏ Ốc Gai: phản % sát thương cận chiến nhận vào.
    /// - Trái Tim Thứ Hai: hết máu thì hồi sinh 1 lần với 50% máu.
    /// Sát thương do vật phẩm gây ra mang cờ Proc nên không kích hoạt tiếp vật phẩm khác.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemProcHandler : MonoBehaviour
    {
        [SerializeField] private float _chainRange = 5f;
        [SerializeField] private int _chainTargets = 2;
        [SerializeField] private float _chainDamageFraction = 0.6f;
        [SerializeField] private float _igniteDuration = 2f;
        [SerializeField] private float _meleeRange = 3.5f;
        [SerializeField] private float _reviveFraction = 0.5f;
        [SerializeField] private float _reviveInvulnerable = 2f;
        [SerializeField] private LineRenderer _lightning;

        private Health _health;
        private PlayerStats _stats;
        private int _livesUsed;
        private float _hideLightningAt;

        public int LivesUsed => _livesUsed;
        public int ChainProcs { get; private set; }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stats = GetComponent<PlayerStats>();
            if (_lightning != null) _lightning.enabled = false;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<HealthDamaged>(OnAnyDamaged);
            EventBus.Subscribe<HealthDied>(OnAnyDied);
            _health.Died += OnSelfDied;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HealthDamaged>(OnAnyDamaged);
            EventBus.Unsubscribe<HealthDied>(OnAnyDied);
            _health.Died -= OnSelfDied;
        }

        /// <summary>Run mới: dùng lại được Trái Tim Thứ Hai.</summary>
        public void ResetRun() => _livesUsed = 0;

        private void Update()
        {
            if (_lightning != null && _lightning.enabled && Time.time >= _hideLightningAt) _lightning.enabled = false;
        }

        private void OnAnyDamaged(HealthDamaged e)
        {
            if (_stats == null || e.Result.Blocked || e.Result.Amount <= 0) return;
            StatSheet s = _stats.Sheet;

            // Mình bị đánh: phản sát thương cận chiến.
            if (e.Target == _health)
            {
                float reflect = s.Bonus(StatType.ReflectMeleePercent);
                if (reflect <= 0f || e.Info.Has(DamageFlags.Proc) || e.Info.Source == null) return;
                if (!e.Info.Source.TryGetComponent(out Health attacker) || attacker.IsDead || attacker.Team == _health.Team) return;
                Vector3 d = attacker.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > _meleeRange) return; // đạn từ xa không bị phản
                Hit(attacker, e.Result.Amount * reflect, DamageType.True);
                return;
            }

            // Mình đánh trúng quái.
            if (e.Info.Source != gameObject || e.Target.Team == _health.Team) return;
            if (e.Info.Has(DamageFlags.Proc) || e.Info.Has(DamageFlags.NoHitReaction)) return; // bỏ qua sát thương theo thời gian và proc

            if (e.Info.Has(DamageFlags.Primary) && s.IgniteChance > 0f && CombatRandom.Rng.Chance(s.IgniteChance) && e.Target.TryGetComponent(out StatusEffectHandler st))
                st.Apply(StatusType.Burn, _igniteDuration, gameObject);

            if (s.ChainLightningChance > 0f && CombatRandom.Rng.Chance(s.ChainLightningChance))
                ChainLightning(e.Target, e.Result.Amount * _chainDamageFraction);
        }

        private readonly List<Health> _chainBuffer = new(8);

        private void ChainLightning(Health from, float damage)
        {
            _chainBuffer.Clear();
            IReadOnlyList<Health> enemies = CombatRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health e = enemies[i];
                if (e == null || e == from || e.IsDead) continue;
                if ((e.transform.position - from.transform.position).sqrMagnitude <= _chainRange * _chainRange) _chainBuffer.Add(e);
            }
            _chainBuffer.Sort((a, b) => (a.transform.position - from.transform.position).sqrMagnitude
                .CompareTo((b.transform.position - from.transform.position).sqrMagnitude));
            int n = Mathf.Min(_chainTargets, _chainBuffer.Count);
            if (n == 0) return;
            ChainProcs++;
            Vector3 prev = from.transform.position + Vector3.up;
            if (_lightning != null) { _lightning.positionCount = n + 1; _lightning.SetPosition(0, prev); }
            for (int i = 0; i < n; i++)
            {
                Hit(_chainBuffer[i], damage, DamageType.True);
                if (_lightning != null) _lightning.SetPosition(i + 1, _chainBuffer[i].transform.position + Vector3.up);
            }
            if (_lightning != null) { _lightning.enabled = true; _hideLightningAt = Time.time + 0.15f; }
        }

        private void Hit(Health target, float amount, DamageType type)
        {
            if (amount < 0.5f) return;
            DamageInfo info = DamageInfo.Simple(amount, _health.Team, gameObject);
            info.Type = type;
            info.Flags = DamageFlags.Proc;
            info.HitPoint = target.transform.position + Vector3.up;
            Hurtbox hb = target.GetComponentInChildren<Hurtbox>();
            if (hb != null) hb.ReceiveHit(info);
            else target.ApplyDamage(info);
        }

        private void OnAnyDied(HealthDied e)
        {
            if (_stats == null || e.Killer != gameObject || e.Target == _health) return;
            float heal = _stats.Sheet.Bonus(StatType.HealOnKill);
            if (heal > 0f) _health.Heal(Mathf.RoundToInt(heal));
        }

        private void OnSelfDied(Health _)
        {
            if (_stats == null) return;
            int lives = Mathf.RoundToInt(_stats.Sheet.Bonus(StatType.ExtraLives));
            if (_livesUsed >= lives) return;
            _livesUsed++;
            _health.Revive(_reviveFraction);
            if (TryGetComponent(out Invulnerability inv)) inv.Grant(_reviveInvulnerable);
            CameraShake.Shake(0.6f);
        }
    }
}
