using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;

namespace MushroomHollow.Gameplay.CameraRig
{
    /// <summary>
    /// Camera isometric cố định góc (GDD: góc nhìn 45°), dựng trên Cinemachine 3:
    /// phối cảnh FOV hẹp, nghiêng <see cref="_pitch"/>, xoay <see cref="_yaw"/>, bám nhân vật
    /// bằng CinemachineFollow ở chế độ WorldSpace (camera không xoay theo nhân vật).
    /// Chỉnh các thông số trong Inspector là thấy ngay (kể cả khi đang Play).
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera), typeof(CinemachineFollow))]
    [DisallowMultipleComponent]
    public sealed class IsoCameraRig : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField, Range(30f, 80f)] private float _pitch = 50f;
        [SerializeField] private float _yaw = 45f;
        [Tooltip("30 m: phòng lớn 20 × 20 m lọt gần trọn màn hình (GDD mục 8: luôn thấy đồng đội).")]
        [SerializeField, Min(2f)] private float _distance = 30f;
        [SerializeField, Range(10f, 60f)] private float _fieldOfView = 30f;
        [Tooltip("Độ trễ bám theo từng trục (s). 0 = bám cứng.")]
        [SerializeField] private Vector3 _positionDamping = new(0.25f, 0.25f, 0.25f);

        private CinemachineCamera _camera;
        private CinemachineFollow _follow;

        public float Yaw => _yaw;
        public Transform Target => _target;

        private void Awake()
        {
            // Nhận rung từ CameraShake (Cinemachine Impulse).
            if (!TryGetComponent(out CinemachineImpulseListener _)) gameObject.AddComponent<CinemachineImpulseListener>();
            Apply();
            if (_target != null) SetTarget(_target);
        }

        /// <summary>Gán nhân vật cho camera bám theo và nhảy ngay tới đó (không trượt từ xa tới).</summary>
        public void SetTarget(Transform target)
        {
            _target = target;
            CacheComponents();
            _camera.Follow = target;
            if (target != null)
            {
                Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
                _camera.ForceCameraPosition(target.position + rotation * new Vector3(0f, 0f, -_distance), rotation);
            }
        }

        private void Apply()
        {
            CacheComponents();
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.rotation = rotation;

            LensSettings lens = _camera.Lens;
            lens.FieldOfView = _fieldOfView;
            _camera.Lens = lens;

            _follow.FollowOffset = rotation * new Vector3(0f, 0f, -_distance);
            TrackerSettings tracker = _follow.TrackerSettings;
            tracker.BindingMode = BindingMode.WorldSpace;
            tracker.PositionDamping = _positionDamping;
            _follow.TrackerSettings = tracker;
        }

        private void CacheComponents()
        {
            if (_camera == null) _camera = GetComponent<CinemachineCamera>();
            if (_follow == null) _follow = GetComponent<CinemachineFollow>();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            Apply();
            if (_target != null && _camera != null && _camera.Follow != _target) _camera.Follow = _target;
        }
#endif
    }
}
