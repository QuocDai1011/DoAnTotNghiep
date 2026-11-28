using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// Kỹ năng Space TẠM THỜI cho giai đoạn T2, mô phỏng "Lao Tới" của Kiếm Sĩ (lướt 5 m, hồi 3 s).
    /// Từ T7, các kỹ năng Space của từng lớp sẽ chuyển sang AbilitySystem; phần chuyển động vẫn dùng
    /// <see cref="PlayerController.StartDash"/>, phần hồi chiêu vẫn dùng <see cref="ChargeCooldown"/>.
    /// Quyết định 3: mọi kỹ năng Space có 0,2 s bất tử. Hướng lướt: theo hướng đang chạy;
    /// đứng yên thì theo hướng ngắm.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [DefaultExecutionOrder(-10)] // chạy trước PlayerController để lướt bắt đầu ngay trong khung hình bấm nút
    [DisallowMultipleComponent]
    public sealed class DashAbility : MonoBehaviour
    {
        [SerializeField] private float _distance = 5f;
        [SerializeField] private float _duration = 0.18f;
        [SerializeField] private float _invulnerableTime = 0.2f;
        [SerializeField] private float _cooldown = 3f;
        [SerializeField, Min(1)] private int _maxCharges = 1;

        private PlayerController _controller;
        private Invulnerability _invulnerability;
        private ChargeCooldown _charges;

        public ChargeCooldown Charges => _charges;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _invulnerability = GetComponent<Invulnerability>();
            _charges = new ChargeCooldown(_cooldown, _maxCharges);
        }

        private void Update()
        {
            _charges.Tick(Time.deltaTime);
            if (_controller.CurrentInput.IsPressed(PlayerButtons.Dash)) TryDash();
        }

        public bool TryDash()
        {
            if (_controller.IsDashing || _controller.MovementLocked || !_charges.IsReady) return false;

            PlayerInputData input = _controller.CurrentInput;
            Vector3 direction = input.Move.sqrMagnitude > 0.01f ? input.MoveWorld
                : input.AimDirection.sqrMagnitude > 0.01f ? input.AimWorld
                : _controller.Facing;

            if (!_controller.StartDash(direction, _distance, _duration)) return false;
            _charges.TryConsume();
            if (_invulnerability != null) _invulnerability.Grant(_invulnerableTime);
            return true;
        }

        /// <summary>Nâng cấp ở Thợ Rèn: thêm lượt lướt liên tiếp.</summary>
        public void SetMaxCharges(int maxCharges) => _charges.SetMaxCharges(maxCharges);
    }
}
