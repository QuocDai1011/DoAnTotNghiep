using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>Thuộc tính ngẫu nhiên của quái tinh anh (GDD mục 5).</summary>
    public enum EliteAffix : byte
    {
        Explosive = 0,   // Nổ Tung: chết thì nổ vùng 3 m sau 1 s
        Swift = 1,       // Nhanh Nhẹn: +40% tốc độ di chuyển và tấn công
        Reflective = 2,  // Khiên Phản: cứ 5 s bật khiên 1 s, chặn đòn và phản sát thương
        Vampiric = 3,    // Hút Máu: hồi máu bằng 30% sát thương gây ra
    }

    /// <summary>
    /// Quái tinh anh (GDD mục 5, T15): một quái thường được nâng lên – to ×1,4, máu ×3, có quầng sáng màu theo thuộc tính
    /// và 1 thuộc tính ngẫu nhiên. Gắn lúc xuất hiện (WaveSpawner), tự gỡ khi quái trả về pool (OnDisable) nên quái dùng lại
    /// từ pool trở về bình thường.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EliteModifier : MonoBehaviour, IDamageReducer
    {
        public const float ScaleFactor = 1.4f, HealthFactor = 3f, SwiftFactor = 1.4f;
        public const float BlastRadius = 3f, BlastDelay = 1f, BlastDamage = 20f;
        public const float ReflectInterval = 5f, ReflectDuration = 1f, ReflectFraction = 0.5f;
        public const float LifeStealFraction = 0.3f;

        private EnemyBrain _brain;
        private Health _health;
        private Vector3 _baseScale;
        private Light _aura;
        private float _reflectStart;
        private bool _applied;

        public EliteAffix Affix { get; private set; }
        public bool IsReflecting => Affix == EliteAffix.Reflective && Time.time >= _reflectStart && Time.time < _reflectStart + ReflectDuration;

        public static string AffixName(EliteAffix a) => a switch
        {
            EliteAffix.Explosive => "Nổ Tung",
            EliteAffix.Swift => "Nhanh Nhẹn",
            EliteAffix.Reflective => "Khiên Phản",
            _ => "Hút Máu",
        };

        public static Color AffixColor(EliteAffix a) => a switch
        {
            EliteAffix.Explosive => new Color(1f, 0.45f, 0.2f),
            EliteAffix.Swift => new Color(0.4f, 1f, 0.5f),
            EliteAffix.Reflective => new Color(0.5f, 0.8f, 1f),
            _ => new Color(0.9f, 0.2f, 0.35f),
        };

        /// <summary>Biến quái thành tinh anh (gọi sau khi quái đã lấy từ pool và đặt máu theo tầng).</summary>
        public static EliteModifier Make(EnemyBrain brain, EliteAffix affix)
        {
            if (brain == null) return null;
            var m = brain.GetComponent<EliteModifier>();
            if (m == null) m = brain.gameObject.AddComponent<EliteModifier>();
            m.Apply(affix);
            return m;
        }

        private void Apply(EliteAffix affix)
        {
            if (_applied) Revert();
            _brain = GetComponent<EnemyBrain>();
            _health = GetComponent<Health>();
            Affix = affix;
            _applied = true;
            _baseScale = transform.localScale;
            transform.localScale = _baseScale * ScaleFactor;
            _health.SetMaxHealth(Mathf.RoundToInt(_health.Max * HealthFactor), refill: true);

            var go = new GameObject("EliteAura");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1.2f;
            _aura = go.AddComponent<Light>();
            _aura.type = LightType.Point;
            _aura.color = AffixColor(affix);
            _aura.range = 3.5f;
            _aura.intensity = 2.5f;
            _aura.shadows = LightShadows.None;

            switch (affix)
            {
                case EliteAffix.Swift:
                    if (_brain != null) { _brain.SpeedMultiplier = SwiftFactor; _brain.AttackSpeedMultiplier = SwiftFactor; }
                    break;
                case EliteAffix.Reflective:
                    _health.AddReducer(this);
                    _health.Parried += OnParried;
                    _reflectStart = Time.time + 1.5f;
                    break;
                case EliteAffix.Vampiric:
                    EventBus.Subscribe<HealthDamaged>(OnAnyDamaged);
                    break;
                case EliteAffix.Explosive:
                    _health.Died += OnDied;
                    break;
            }
            EventBus.Publish(new FloatingText("Tinh anh · " + AffixName(affix), transform.position + Vector3.up * 2.4f, AffixColor(affix)));
        }

        private void Update()
        {
            if (!_applied || Affix != EliteAffix.Reflective) return;
            if (Time.time >= _reflectStart + ReflectDuration) _reflectStart += ReflectInterval;
            if (_aura != null) _aura.intensity = IsReflecting ? 6f : 2.5f;
        }

        // ---------- Khiên Phản ----------
        public float GetReduction(in DamageInfo info) => IsReflecting && !info.Has(DamageFlags.Proc) ? 1f : 0f;

        private void OnParried(Health h, DamageInfo info)
        {
            if (info.Source == null || !info.Source.TryGetComponent(out Health attacker) || attacker.IsDead || attacker.Team == _health.Team) return;
            DamageInfo back = DamageInfo.Simple(Mathf.Max(1f, info.BaseDamage * ReflectFraction), Team.Enemy, gameObject);
            back.Flags = DamageFlags.Proc;
            back.HitPoint = attacker.transform.position + Vector3.up;
            Hurtbox hb = attacker.GetComponentInChildren<Hurtbox>();
            if (hb != null) hb.ReceiveHit(back); else attacker.ApplyDamage(back);
            EventBus.Publish(new FloatingText("Phản!", transform.position + Vector3.up * 2f, AffixColor(Affix)));
        }

        // ---------- Hút Máu ----------
        private void OnAnyDamaged(HealthDamaged e)
        {
            if (e.Info.Source != gameObject || e.Result.Amount <= 0 || _health.IsDead) return;
            _health.Heal(Mathf.Max(1, Mathf.RoundToInt(e.Result.Amount * LifeStealFraction)));
        }

        // ---------- Nổ Tung ----------
        private void OnDied(Health h)
        {
            var go = new GameObject("EliteBlast");
            go.transform.position = transform.position;
            go.AddComponent<DelayedBlast>().Begin(BlastDelay, BlastRadius, BlastDamage * EnemyScaling.DamageMultiplier);
        }

        /// <summary>Gỡ tinh anh (trả về pool): kích thước, máu, tốc độ, quầng sáng.</summary>
        public void Revert()
        {
            if (!_applied) return;
            _applied = false;
            transform.localScale = _baseScale;
            if (_brain != null) { _brain.SpeedMultiplier = 1f; _brain.AttackSpeedMultiplier = 1f; }
            if (_health != null)
            {
                _health.RemoveReducer(this);
                _health.Parried -= OnParried;
                _health.Died -= OnDied;
            }
            EventBus.Unsubscribe<HealthDamaged>(OnAnyDamaged);
            if (_aura != null) Destroy(_aura.gameObject);
            _aura = null;
        }

        private void OnDisable()
        {
            Revert();
            Destroy(this);
        }
    }
}
