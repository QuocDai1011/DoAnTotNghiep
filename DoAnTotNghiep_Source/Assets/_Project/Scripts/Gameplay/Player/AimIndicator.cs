using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// Đặt một vật đánh dấu (vòng tròn nhỏ) tại điểm ngắm trên sàn. Bản tạm của T2;
    /// đồ họa thật (con trỏ ngắm, đường ngắm tay cầm) làm ở giai đoạn Hoàn thiện.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AimIndicator : MonoBehaviour
    {
        [SerializeField] private PlayerController _controller;
        [SerializeField] private Transform _marker;
        [SerializeField] private float _heightOffset = 0.03f;

        private void Awake()
        {
            if (_controller == null) _controller = GetComponentInParent<PlayerController>();
            if (_marker != null) _marker.SetParent(null, true); // tách khỏi nhân vật để không xoay theo
        }

        private void OnDestroy()
        {
            if (_marker != null) Destroy(_marker.gameObject);
        }

        private void LateUpdate()
        {
            if (_controller == null || _marker == null) return;
            Vector3 p = _controller.CurrentInput.AimPoint;
            if (p == Vector3.zero && _controller.CurrentInput.AimDirection == Vector2.zero) return;
            p.y = _controller.transform.position.y + _heightOffset;
            _marker.position = p;
        }
    }
}
