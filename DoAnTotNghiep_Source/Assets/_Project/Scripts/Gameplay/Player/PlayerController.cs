using System;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// Di chuyển nhân vật người chơi (TDD mục 4):
    /// - Dùng CharacterController (không dùng Rigidbody) để điều khiển chính xác, không trượt.
    /// - Tăng/giảm tốc trong 0,08 s.
    /// - Luôn quay mặt theo hướng ngắm (chuột / cần phải).
    /// - Cung cấp chuyển động lướt (dash) cho các kỹ năng Space của từng lớp.
    /// Chỉ đọc <see cref="PlayerInputData"/> nên không phụ thuộc thiết bị hay camera.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Di chuyển")]
        [Tooltip("Tốc độ chạy (m/s). Sau này lấy từ ClassDefinition: Kiếm Sĩ 5,0 · Cung Thủ 6,0 · Pháp Sư 5,5.")]
        [SerializeField] private float _moveSpeed = 5f;
        [Tooltip("Thời gian tăng tốc từ 0 lên tối đa và ngược lại (s).")]
        [SerializeField] private float _accelerationTime = 0.08f;
        [Tooltip("Tốc độ xoay mặt (độ/giây).")]
        [SerializeField] private float _turnSpeed = 1440f;
        [SerializeField] private float _gravity = -25f;
        [Tooltip("Tốc độ tắt dần của vận tốc ngoài (bật lùi, nhích người khi chém), 1/s.")]
        [SerializeField] private float _externalDamping = 12f;

        private CharacterController _characterController;
        private IPlayerInputSource _input;
        private Combat.Health _health;
        private Combat.StatusEffectHandler _status;
        private float _slipperyUntil = float.NegativeInfinity;
        private float _slipperyAcceleration;
        private Vector3 _velocity;         // vận tốc ngang do input (m/s)
        private Vector3 _externalVelocity;  // bật lùi, nhích người khi chém
        private float _verticalSpeed;

        private bool _isDashing;
        private Vector3 _dashVelocity;
        private float _dashTimeLeft;

        public event Action DashStarted;
        public event Action DashEnded;

        public float MoveSpeed { get => _moveSpeed; set => _moveSpeed = Mathf.Max(0f, value); }

        /// <summary>Hệ số tốc độ từ hiệu ứng (Chậm, vật phẩm Lông Vũ Gió...). 1 = bình thường.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Hệ số tốc độ do hành động đang làm (đi chậm khi chém, gồng tên...). Tách riêng khỏi hiệu ứng.</summary>
        public float ActionSpeedMultiplier { get; set; } = 1f;

        /// <summary>Khóa di chuyển bằng input (đang gồng đòn, bị choáng...). Lướt vẫn chạy hết.</summary>
        public bool MovementLocked { get; set; }

        /// <summary>Khóa xoay mặt theo hướng ngắm (ví dụ giữa nhát chém).</summary>
        public bool RotationLocked { get; set; }

        public bool IsDashing => _isDashing;
        public Vector3 Velocity => _isDashing ? _dashVelocity : _velocity;
        public Vector3 Facing => transform.forward;
        /// <summary>Input của khung hình. Đã chết thì trả về rỗng: không chạy, chém, lướt được (mọi script đọc qua đây).</summary>
        public PlayerInputData CurrentInput
        {
            get
            {
                if (_input == null) return default;
                if (!IsDead) return _input.Current;
                if (!GhostMode) return default;
                // Hồn ma (co-op): chỉ đi lại và quay hướng, không đánh / lướt / tương tác.
                PlayerInputData d = _input.Current;
                return new PlayerInputData { Move = d.Move, AimDirection = d.AimDirection, AimPoint = d.AimPoint, IsStickAim = d.IsStickAim };
            }
        }

        /// <summary>Hồn ma co-op (quyết định 11): đã chết nhưng vẫn đi lại tự do; không tấn công, quái không nhắm.</summary>
        public bool GhostMode { get; set; }
        public bool IsDead => _health != null && _health.IsDead;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _input ??= GetComponent<IPlayerInputSource>();
            _health = GetComponent<Combat.Health>();
            _status = GetComponent<Combat.StatusEffectHandler>();
        }

        /// <summary>Đổi nguồn input (test, hoặc tầng mạng gắn input khác).</summary>
        public void SetInputSource(IPlayerInputSource source) => _input = source;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            ApplyGravity();

            Vector3 external = _externalVelocity;
            _externalVelocity *= Mathf.Exp(-_externalDamping * dt);
            if (_externalVelocity.sqrMagnitude < 0.0001f) _externalVelocity = Vector3.zero;

            if (_isDashing)
            {
                _characterController.Move((_dashVelocity + Vector3.up * _verticalSpeed) * dt);
                _dashTimeLeft -= dt;
                if (_dashTimeLeft <= 0f) EndDash();
                return;
            }

            PlayerInputData input = CurrentInput;
            float speed = CurrentMaxSpeed;
            Vector3 target = MovementLocked ? Vector3.zero : input.MoveWorld * speed;
            float accel = IsOnSlipperyFloor ? Mathf.Max(_accelerationTime, _slipperyAcceleration) : _accelerationTime;
            _velocity = MovementMath.StepVelocity(_velocity, target, Mathf.Max(_moveSpeed, 0.01f), accel, dt);
            _characterController.Move((_velocity + external + Vector3.up * _verticalSpeed) * dt);

            if (!RotationLocked) FaceTowards(input.AimWorld, dt);
        }

        private float CurrentMaxSpeed => _moveSpeed * Mathf.Max(0f, SpeedMultiplier) * Mathf.Max(0f, ActionSpeedMultiplier)
                                         * (_status != null ? _status.SpeedMultiplier : 1f); // hiệu ứng Chậm (tơ nhện...)

        /// <summary>Đang đứng trên sàn trơn (Hang Pha Lê): tăng/giảm tốc chậm hẳn nên bị trượt theo quán tính.</summary>
        public bool IsOnSlipperyFloor => Time.time < _slipperyUntil;

        /// <summary>
        /// Vùng sàn trơn gọi mỗi khung hình khi người chơi đứng trong vùng. <paramref name="accelerationTime"/>: thời gian
        /// tăng/giảm tốc trên băng (bình thường 0,08 s). Hết gọi thì sau 0,1 s trở lại bình thường.
        /// </summary>
        public void SetSlippery(float accelerationTime)
        {
            _slipperyAcceleration = accelerationTime;
            _slipperyUntil = Time.time + 0.1f;
        }

        /// <summary>Cộng vận tốc tức thời, tự tắt dần (bật lùi khi trúng đòn, nhích người khi chém).</summary>
        public void AddExternalVelocity(Vector3 velocity)
        {
            velocity.y = 0f;
            _externalVelocity += velocity;
        }

        /// <summary>Quay mặt ngay lập tức (đầu mỗi nhát đánh, để đòn đi đúng hướng ngắm).</summary>
        public void FaceImmediately(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        /// <summary>
        /// Bắt đầu lướt theo <paramref name="direction"/> (trên mặt sàn), đi được <paramref name="distance"/> m
        /// trong <paramref name="duration"/> giây. Va tường thì dừng theo CharacterController.
        /// </summary>
        public bool StartDash(Vector3 direction, float distance, float duration)
        {
            direction.y = 0f;
            if (_isDashing || direction.sqrMagnitude < 0.0001f || duration <= 0f) return false;

            direction.Normalize();
            _isDashing = true;
            _dashTimeLeft = duration;
            _dashVelocity = direction * (distance / duration);
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            DashStarted?.Invoke();
            return true;
        }

        public void CancelDash()
        {
            if (_isDashing) EndDash();
        }

        /// <summary>Dịch chuyển tức thời (đặt vị trí xuất phát, kỹ năng Dịch Chuyển của Pháp Sư).</summary>
        public void Teleport(Vector3 position)
        {
            CancelDash();
            _characterController.enabled = false;
            transform.position = position;
            _characterController.enabled = true;
            _velocity = Vector3.zero;
            _externalVelocity = Vector3.zero;
        }

        private void EndDash()
        {
            _isDashing = false;
            // Giữ quán tính theo hướng lướt, PlayerController sẽ tự giảm tốc về input hiện tại.
            _velocity = _dashVelocity.normalized * CurrentMaxSpeed;
            DashEnded?.Invoke();
        }

        private void ApplyGravity()
        {
            if (_characterController.isGrounded && _verticalSpeed < 0f) _verticalSpeed = -2f; // ghì nhẹ xuống sàn
            else _verticalSpeed += _gravity * Time.deltaTime;
        }

        private void FaceTowards(Vector3 direction, float dt)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, _turnSpeed * dt);
        }
    }
}
