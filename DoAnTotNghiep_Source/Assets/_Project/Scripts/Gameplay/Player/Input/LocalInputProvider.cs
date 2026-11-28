using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// Đọc bàn phím + chuột và tay cầm qua Input System, chuyển thành <see cref="PlayerInputData"/>
    /// trong hệ tọa độ thế giới. Chạy trước mọi script gameplay trong khung hình.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class LocalInputProvider : MonoBehaviour, IPlayerInputSource
    {
        private const string MapName = "Gameplay";

        [SerializeField] private InputActionAsset _actions;
        [Tooltip("Để trống thì dùng Camera.main.")]
        [SerializeField] private Camera _camera;
        [Tooltip("Khoảng cách điểm ngắm phía trước nhân vật khi ngắm bằng cần phải (m).")]
        [SerializeField] private float _stickAimDistance = 6f;
        [Tooltip("Cần phải phải đẩy quá ngưỡng này mới tính là đang ngắm.")]
        [SerializeField, Range(0.05f, 0.9f)] private float _stickAimDeadzone = 0.3f;
        [Header("Hỗ trợ ngắm (tay cầm)")]
        [SerializeField, Range(0f, 1f)] private float _aimAssistStrength = 0.85f;
        [SerializeField, Range(0f, 45f)] private float _aimAssistAngle = 20f;
        [SerializeField, Min(0f)] private float _aimAssistRange = 9f;

        private InputActionMap _map;
        private InputAction _move, _aimPointer, _aimStick;
        private InputAction _attack, _skill, _special, _dash, _interact, _potion, _ping, _mapAction, _pause;

        private PlayerInputData _current;
        private Vector2 _lastAimDirection = new(0.7071f, 0.7071f); // mặc định hướng "lên" màn hình với camera xoay 45°
        private Vector2 _lastPointerPosition;
        private bool _usingStickAim;

        public PlayerInputData Current => _current;

        private void Awake()
        {
            if (_actions == null)
            {
                Debug.LogError("[LocalInputProvider] Chưa gán InputActionAsset.", this);
                enabled = false;
                return;
            }
            _map = _actions.FindActionMap(MapName, throwIfNotFound: true);
            _move = _map.FindAction("Move", true);
            _aimPointer = _map.FindAction("AimPointer", true);
            _aimStick = _map.FindAction("AimStick", true);
            _attack = _map.FindAction("Attack", true);
            _skill = _map.FindAction("Skill", true);
            _special = _map.FindAction("Special", true);
            _dash = _map.FindAction("Dash", true);
            _interact = _map.FindAction("Interact", true);
            _potion = _map.FindAction("UsePotion", true);
            _ping = _map.FindAction("Ping", true);
            _mapAction = _map.FindAction("Map", true);
            _pause = _map.FindAction("Pause", true);
        }

        private void OnEnable() => _map?.Enable();

        private void OnDisable()
        {
            _map?.Disable();
            _current = default;
        }

        private void Update()
        {
            // Đang mở bảng UI (chọn phần thưởng...): không gửi input gameplay để bấm thẻ không thành chém/bắn.
            if (MushroomHollow.Core.InputGate.GameplayBlocked)
            {
                _current = new PlayerInputData { AimDirection = _lastAimDirection, AimPoint = transform.position };
                return;
            }

            Camera cam = _camera != null ? _camera : Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : 45f;
            Vector3 origin = transform.position;

            var data = new PlayerInputData();

            // --- Di chuyển ---
            Vector2 move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            data.Move = IsoInputMath.CameraRelative(move, yaw);

            // --- Ngắm: chuyển chế độ theo thiết bị vừa dùng ---
            Vector2 stick = _aimStick.ReadValue<Vector2>();
            Vector2 pointer = _aimPointer.ReadValue<Vector2>();
            bool stickActive = stick.sqrMagnitude > _stickAimDeadzone * _stickAimDeadzone;
            if (stickActive) _usingStickAim = true;
            else if ((pointer - _lastPointerPosition).sqrMagnitude > 4f) _usingStickAim = false; // chuột di chuyển > 2 px
            _lastPointerPosition = pointer;

            if (_usingStickAim)
            {
                if (stickActive) _lastAimDirection = IsoInputMath.CameraRelative(stick.normalized, yaw);
                else if (data.Move.sqrMagnitude > 0.01f) _lastAimDirection = data.Move.normalized; // thả cần phải: nhìn theo hướng chạy
                data.AimPoint = origin + new Vector3(_lastAimDirection.x, 0f, _lastAimDirection.y) * _stickAimDistance;
            }
            else if (cam != null)
            {
                // Chiếu tia từ chuột xuống mặt phẳng sàn tại độ cao chân nhân vật (không cần collider).
                var plane = new Plane(Vector3.up, origin);
                Ray ray = cam.ScreenPointToRay(pointer);
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 hit = ray.GetPoint(enter);
                    data.AimPoint = hit;
                    if (IsoInputMath.TryFlatDirection(origin, hit, out Vector2 dir)) _lastAimDirection = dir;
                }
                else
                {
                    data.AimPoint = origin + new Vector3(_lastAimDirection.x, 0f, _lastAimDirection.y) * _stickAimDistance;
                }
            }
            data.AimDirection = _lastAimDirection;
            data.IsStickAim = _usingStickAim;

            // Hỗ trợ ngắm chỉ cho tay cầm; không ghi vào _lastAimDirection để hướng ngắm không "trôi" theo quái.
            if (_usingStickAim && _aimAssistStrength > 0f)
            {
                data.AimDirection = AimAssist.ApplyToEnemies(origin, _lastAimDirection, _aimAssistAngle, _aimAssistRange, _aimAssistStrength);
                data.AimPoint = origin + new Vector3(data.AimDirection.x, 0f, data.AimDirection.y) * _stickAimDistance;
            }

            // --- Nút ---
            Read(_attack, PlayerButtons.Attack, ref data);
            Read(_skill, PlayerButtons.Skill, ref data);
            Read(_special, PlayerButtons.Special, ref data);
            Read(_dash, PlayerButtons.Dash, ref data);
            Read(_interact, PlayerButtons.Interact, ref data);
            Read(_potion, PlayerButtons.UsePotion, ref data);
            Read(_ping, PlayerButtons.Ping, ref data);
            Read(_mapAction, PlayerButtons.Map, ref data);
            Read(_pause, PlayerButtons.Pause, ref data);

            _current = data;
        }

        private static void Read(InputAction action, PlayerButtons button, ref PlayerInputData data)
        {
            if (action.IsPressed()) data.Held |= button;
            if (action.WasPressedThisFrame()) data.Pressed |= button;
            if (action.WasReleasedThisFrame()) data.Released |= button;
        }
    }
}
