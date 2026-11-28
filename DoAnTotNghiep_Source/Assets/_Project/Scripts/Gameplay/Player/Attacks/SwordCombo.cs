using System;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player.Attacks
{
    /// <summary>
    /// Đòn thường của Kiếm Sĩ Nấm (GDD mục 4): chuỗi 3 nhát, nhát 3 gây 200% sát thương và đẩy lùi.
    /// Mỗi nhát chia 3 pha theo tỉ lệ thời gian một lần đánh (1 / tốc đánh):
    ///   Gồng (windup) → Chém (active, hitbox bật) → Hồi (recovery).
    /// Bấm/giữ chuột trái trong lúc chém thì nối nhát kế tiếp; nghỉ quá <see cref="_comboResetTime"/> thì về nhát 1.
    /// Lướt (Space) hủy đòn ngay.
    ///
    /// Là đòn thường (ô 0) của Kiếm Sĩ trong AbilitySystem (<see cref="IPrimaryAttack"/>): chạy mỗi khung hình,
    /// AbilityRunner chặn khi đang dùng kỹ năng khác.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(CombatStats))]
    [DisallowMultipleComponent]
    public sealed class SwordCombo : MonoBehaviour, IPrimaryAttack
    {
        [Serializable]
        private struct ComboStep
        {
            [Tooltip("Hệ số sát thương so với sát thương gốc (2 = 200%).")]
            public float DamageMultiplier;
            [Tooltip("Tốc độ bật lùi mục tiêu (m/s).")]
            public float Knockback;
            [Tooltip("Quãng nhích người về phía trước (m).")]
            public float Lunge;
            [Tooltip("Góc thanh kiếm lúc bắt đầu và kết thúc nhát chém (độ, quanh trục Y).")]
            public float SwingFrom;
            public float SwingTo;
            [Tooltip("Hit-stop khi trúng (s).")]
            public float HitStop;
        }

        public enum Phase { Idle, Windup, Active, Recovery }

        [Header("Tham chiếu")]
        [SerializeField] private Hitbox _hitbox;
        [SerializeField] private Transform _swordPivot;
        [SerializeField] private TrailRenderer _trail;

        [Header("Chỉ số")]
        [SerializeField] private float _baseDamage = 18f;
        [SerializeField] private ComboStep[] _steps =
        {
            new() { DamageMultiplier = 1f, Knockback = 3f, Lunge = 0.35f, SwingFrom = 75f, SwingTo = -75f, HitStop = 0.05f },
            new() { DamageMultiplier = 1f, Knockback = 3f, Lunge = 0.35f, SwingFrom = -75f, SwingTo = 75f, HitStop = 0.05f },
            new() { DamageMultiplier = 2f, Knockback = 12f, Lunge = 0.8f, SwingFrom = 100f, SwingTo = -100f, HitStop = 0.08f },
        };
        [SerializeField] private float _critHitStop = 0.12f;

        [Header("Nhịp đòn (tỉ lệ của một lần đánh)")]
        [SerializeField, Range(0f, 0.6f)] private float _windupFraction = 0.25f;
        [SerializeField, Range(0.05f, 0.6f)] private float _activeFraction = 0.2f;
        [Tooltip("Từ thời điểm này (tỉ lệ) có thể nối nhát kế tiếp.")]
        [SerializeField, Range(0.3f, 1f)] private float _chainFraction = 0.7f;
        [SerializeField] private float _comboResetTime = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _moveSpeedWhileAttacking = 0.35f;
        [SerializeField] private float _swordRestAngle = 60f;

        private PlayerController _controller;
        private CombatStats _stats;
        private PlayerEnergy _energy;

        private Phase _phase = Phase.Idle;
        private int _step;
        private float _time;
        private float _swingDuration;
        private float _idleTime;
        private bool _queued;
        private bool _hitStopDoneThisSwing;

        public Phase CurrentPhase => _phase;
        public int CurrentStep => _step;
        public bool IsAttacking => _phase != Phase.Idle;

        /// <summary>AbilityRunner chặn đòn thường khi đang giơ khiên / đang dùng kỹ năng.</summary>
        public bool Suppressed { get; set; }

        /// <summary>Sát thương gốc của lớp (ClassDefinition nạp vào).</summary>
        public float BaseDamage { get => _baseDamage; set => _baseDamage = Mathf.Max(0f, value); }

        public void CancelAttack() => Cancel();

        /// <summary>Gán vệt chém (nằm trong model, đổi khi đổi lớp).</summary>
        public void SetTrail(TrailRenderer trail)
        {
            _trail = trail;
            if (_trail != null) _trail.emitting = false;
        }

        /// <summary>Báo khi đòn trúng (Nộ của Kiếm Sĩ, vật phẩm "khi đánh trúng" sẽ dùng ở T7–T8).</summary>
        public event HitHandler Hit;

        /// <summary>Bắt đầu một nhát: (chỉ số nhát 0..2, thời lượng nhát tính bằng giây). Animator dùng để khớp tốc độ.</summary>
        public event Action<int, float> SwingStarted;

        /// <summary>Đòn bị hủy giữa chừng (lướt, bị choáng).</summary>
        public event Action Cancelled;

        /// <summary>Thời điểm bắt đầu pha chém, tính theo tỉ lệ của một nhát (để khớp animation).</summary>
        public float ActiveStartFraction => _windupFraction;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stats = GetComponent<CombatStats>();
            _energy = GetComponent<PlayerEnergy>();
            if (_trail != null) _trail.emitting = false;
            SetSwordAngle(_swordRestAngle);
        }

        private void OnEnable()
        {
            if (_hitbox != null) _hitbox.Hit += OnHit;
            _controller.DashStarted += Cancel;
        }

        private void OnDisable()
        {
            if (_hitbox != null) _hitbox.Hit -= OnHit;
            _controller.DashStarted -= Cancel;
            Cancel();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // đang hit-stop

            PlayerInputData input = _controller.CurrentInput;
            bool pressed = input.IsPressed(PlayerButtons.Attack);
            bool held = input.IsHeld(PlayerButtons.Attack);

            if (Suppressed) { pressed = held = false; }

            if (_phase == Phase.Idle)
            {
                _idleTime += dt;
                if (_idleTime > _comboResetTime) _step = 0;
                if ((pressed || held) && !_controller.IsDashing) StartSwing(input);
                return;
            }

            if (pressed || (held && _phase != Phase.Windup)) _queued = true;

            _time += dt;
            float t = _time / _swingDuration;
            float activeStart = _windupFraction;
            float activeEnd = _windupFraction + _activeFraction;

            if (_phase == Phase.Windup && t >= activeStart) EnterActive();

            if (_phase == Phase.Active)
            {
                float k = Mathf.Clamp01((t - activeStart) / _activeFraction);
                ComboStep s = _steps[_step];
                SetSwordAngle(Mathf.Lerp(s.SwingFrom, s.SwingTo, EaseOut(k)));
                if (t >= activeEnd) EnterRecovery();
            }

            if (_phase == Phase.Recovery)
            {
                if (_queued && t >= _chainFraction)
                {
                    AdvanceStep();
                    StartSwing(input);
                    return;
                }
                if (t >= 1f) FinishSwing();
            }
        }

        private void StartSwing(in PlayerInputData input)
        {
            _phase = Phase.Windup;
            _time = 0f;
            _idleTime = 0f;
            _queued = false;
            _hitStopDoneThisSwing = false;
            _swingDuration = 1f / _stats.AttacksPerSecond;

            _controller.FaceImmediately(input.AimWorld);
            _controller.RotationLocked = true;
            _controller.ActionSpeedMultiplier = _moveSpeedWhileAttacking;
            SetSwordAngle(_steps[_step].SwingFrom);
            SwingStarted?.Invoke(_step, _swingDuration);
        }

        private void EnterActive()
        {
            _phase = Phase.Active;
            ComboStep s = _steps[_step];

            _controller.AddExternalVelocity(transform.forward * (s.Lunge * 12f)); // quãng ≈ vận tốc / damping (12)
            if (_trail != null) { _trail.Clear(); _trail.emitting = true; }

            if (_hitbox != null)
            {
                DamageInfo damage = _stats.CreatePrimaryDamage(_baseDamage * s.DamageMultiplier, s.Knockback);
                _hitbox.Begin(damage);
            }
        }

        private void EnterRecovery()
        {
            _phase = Phase.Recovery;
            if (_hitbox != null) _hitbox.End();
            if (_trail != null) _trail.emitting = false;
            _controller.RotationLocked = false;
            SetSwordAngle(_steps[_step].SwingTo);
        }

        private void FinishSwing()
        {
            AdvanceStep();
            _phase = Phase.Idle;
            _idleTime = 0f;
            _controller.ActionSpeedMultiplier = 1f;
            SetSwordAngle(_swordRestAngle);
        }

        private void AdvanceStep() => _step = (_step + 1) % _steps.Length;

        /// <summary>Hủy đòn đang ra (lướt, bị choáng). Combo quay về nhát 1.</summary>
        public void Cancel()
        {
            bool wasAttacking = _phase != Phase.Idle;
            if (_hitbox != null) _hitbox.End();
            if (_trail != null) _trail.emitting = false;
            if (_controller != null)
            {
                _controller.RotationLocked = false;
                _controller.ActionSpeedMultiplier = 1f;
            }
            _phase = Phase.Idle;
            _step = 0;
            _queued = false;
            SetSwordAngle(_swordRestAngle);
            if (wasAttacking) Cancelled?.Invoke();
        }

        private void OnHit(Hurtbox target, in DamageInfo info, in DamageResult result)
        {
            if (result.Blocked) return;
            if (!_hitStopDoneThisSwing)
            {
                _hitStopDoneThisSwing = true; // một nhát trúng nhiều quái chỉ dừng hình một lần
                if (_energy != null) _energy.ReportPrimaryHit(); // Nộ: +5 mỗi nhát trúng (1 lần/nhát)
                HitStop.Trigger(result.IsCritical ? _critHitStop : _steps[_step].HitStop);
            }
            CameraShake.Shake(CameraShake.ForceFromDamage(result.Amount));
            Hit?.Invoke(target, info, result);
        }

        private void SetSwordAngle(float yaw)
        {
            if (_swordPivot != null) _swordPivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
    }
}
