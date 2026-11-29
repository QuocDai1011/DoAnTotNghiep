using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Player;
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
    /// T15 (đủ 30 vật phẩm): hút máu, Hạt Vàng khi hạ quái, làm chậm khi đánh trúng, khiên khi vào phòng chiến đấu,
    /// giảm sát thương khi máu thấp, hồi máu khi không trúng đòn, quái bị hạ phát nổ, sét khi lướt né.
    /// Sát thương do vật phẩm gây ra mang cờ Proc nên không kích hoạt tiếp vật phẩm khác.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemProcHandler : MonoBehaviour, IDamageReducer
    {
        public const float LowHealthThreshold = 0.4f;
        public const float SlowAmount = 0.3f, SlowDuration = 1.5f;
        public const float ExplodeRadius = 2.5f, ExplodeDamage = 20f;
        public const float DashLightningRange = 6f;
        public const int DashLightningTargets = 3;
        public const float RegenDelay = 3f, RoomShieldDuration = 20f;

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
        private PlayerController _controller;
        private Wallet _wallet;
        private float _lifeStealCarry, _regenCarry, _lastHurtTime = -10f;
        private int _livesUsed;
        private float _hideLightningAt;

        public int LivesUsed => _livesUsed;
        public int ChainProcs { get; private set; }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stats = GetComponent<PlayerStats>();
            _controller = GetComponent<PlayerController>();
            _wallet = GetComponent<Wallet>();
            if (_lightning != null) _lightning.enabled = false;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<HealthDamaged>(OnAnyDamaged);
            EventBus.Subscribe<HealthDied>(OnAnyDied);
            EventBus.Subscribe<RoomCombatStarted>(OnRoomCombat);
            _health.Died += OnSelfDied;
            _health.AddReducer(this);
            if (_controller != null) _controller.DashStarted += OnDash;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HealthDamaged>(OnAnyDamaged);
            EventBus.Unsubscribe<HealthDied>(OnAnyDied);
            EventBus.Unsubscribe<RoomCombatStarted>(OnRoomCombat);
            _health.Died -= OnSelfDied;
            _health.RemoveReducer(this);
            if (_controller != null) _controller.DashStarted -= OnDash;
        }

        /// <summary>Run mới: dùng lại được Trái Tim Thứ Hai.</summary>
        public void ResetRun() => _livesUsed = 0;

        private void Update()
        {
            if (_lightning != null && _lightning.enabled && Time.time >= _hideLightningAt) _lightning.enabled = false;

            // Mật Ong Đom Đóm: hồi % máu tối đa mỗi giây khi đã 3 s không trúng đòn.
            float regen = _stats != null ? _stats.Sheet.Bonus(StatType.Regen) : 0f;
            if (regen > 0f && !_health.IsDead && _health.Current < _health.Max && Time.time - _lastHurtTime >= RegenDelay)
            {
                _regenCarry += _health.Max * regen * Time.deltaTime;
                if (_regenCarry >= 1f)
                {
                    int n = Mathf.FloorToInt(_regenCarry);
                    _regenCarry -= n;
                    _health.Heal(n);
                }
            }
        }

        /// <summary>Bùa Vỏ Ốc: giảm sát thương nhận khi dưới 40% máu.</summary>
        public float GetReduction(in DamageInfo info)
        {
            if (_stats == null || _health.Normalized >= LowHealthThreshold) return 0f;
            return _stats.Sheet.LowHealthReduction;
        }

        /// <summary>Chuông Gió Sương: vào phòng chiến đấu nhận khiên hấp thụ.</summary>
        private void OnRoomCombat(RoomCombatStarted e)
        {
            float shield = _stats != null ? _stats.Sheet.Bonus(StatType.RoomShield) : 0f;
            if (shield > 0f && !_health.IsDead) _health.AddShield(Mathf.RoundToInt(shield), RoomShieldDuration);
        }

        /// <summary>Lông Đuôi Sét: lướt né thì sét đánh 3 quái gần nhất.</summary>
        private void OnDash()
        {
            float dmg = _stats != null ? _stats.Sheet.Bonus(StatType.DashLightning) : 0f;
            if (dmg <= 0f) return;
            _chainBuffer.Clear();
            IReadOnlyList<Health> enemies = CombatRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health e = enemies[i];
                if (e != null && !e.IsDead && (e.transform.position - transform.position).sqrMagnitude <= DashLightningRange * DashLightningRange) _chainBuffer.Add(e);
            }
            _chainBuffer.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude.CompareTo((b.transform.position - transform.position).sqrMagnitude));
            int n = Mathf.Min(DashLightningTargets, _chainBuffer.Count);
            if (n == 0) return;
            DashLightningProcs++;
            if (_lightning != null) { _lightning.positionCount = n + 1; _lightning.SetPosition(0, transform.position + Vector3.up); }
            for (int i = 0; i < n; i++)
            {
                Health t = _chainBuffer[i];
                if (_lightning != null) _lightning.SetPosition(i + 1, t.transform.position + Vector3.up);
                Hit(t, dmg, DamageType.True);
            }
            if (_lightning != null) { _lightning.enabled = true; _hideLightningAt = Time.time + 0.15f; }
        }

        public int DashLightningProcs { get; private set; }
        public int Explosions { get; private set; }

        private void OnAnyDamaged(HealthDamaged e)
        {
            if (_stats == null || e.Result.Blocked || e.Result.Amount <= 0) return;
            StatSheet s = _stats.Sheet;

            // Mình bị đánh: phản sát thương cận chiến.
            if (e.Target == _health)
            {
                _lastHurtTime = Time.time;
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

            // Nhựa Cây Dính: làm chậm.
            float slow = s.Bonus(StatType.SlowOnHitChance);
            if (slow > 0f && CombatRandom.Rng.Chance(Mathf.Min(1f, slow)) && e.Target.TryGetComponent(out StatusEffectHandler st2))
                st2.Apply(StatusType.Slow, SlowDuration, gameObject, SlowAmount);

            // Rễ Hút Sinh Lực: hồi máu theo % sát thương gây ra (cộng dồn phần lẻ).
            float ls = s.Bonus(StatType.LifeSteal);
            if (ls > 0f && !_health.IsDead)
            {
                _lifeStealCarry += e.Result.Amount * ls;
                if (_lifeStealCarry >= 1f)
                {
                    int n = Mathf.FloorToInt(_lifeStealCarry);
                    _lifeStealCarry -= n;
                    _health.Heal(n);
                }
            }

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
            if (e.Target.Team != Team.Enemy) return;
            // Túi Nấm Vàng: thêm Hạt Vàng mỗi lần hạ quái.
            int gold = Mathf.RoundToInt(_stats.Sheet.Bonus(StatType.GoldOnKill));
            if (gold > 0 && _wallet != null) _wallet.AddGold(gold);
            // Nấm Nổ Bom: quái bị hạ có cơ hội nổ, trúng quái xung quanh.
            float boom = _stats.Sheet.Bonus(StatType.ExplodeOnKillChance);
            if (boom > 0f && CombatRandom.Rng.Chance(Mathf.Min(1f, boom))) Explode(e.Target.transform.position);
        }

        private void Explode(Vector3 at)
        {
            Explosions++;
            CameraShake.Shake(0.25f);
            EventBus.Publish(new FloatingText("Nổ!", at + Vector3.up * 1.5f, new Color(1f, 0.6f, 0.25f)));
            DamageInfo info = DamageInfo.Simple(ExplodeDamage, _health.Team, gameObject);
            info.Flags = DamageFlags.Proc;
            info.Knockback = 4f;
            AreaDamage.Apply(at, ExplodeRadius, info, PhysicsLayers.EnemyHurtboxMask);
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
