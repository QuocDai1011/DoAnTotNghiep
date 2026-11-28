using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Bật lùi khi trúng đòn. Vận tốc ban đầu giảm dần theo hàm mũ (<see cref="_damping"/>),
    /// quãng đường ≈ vận tốc / damping (ví dụ 10 m/s, damping 10 → khoảng 1 m).
    /// - Người chơi: chuyển cho PlayerController (cộng vào vận tốc ngoài).
    /// - Có CharacterController: tự di chuyển bằng nó (dừng khi va tường).
    /// - Có NavMeshAgent (quái): dùng NavMeshAgent.Move để không bị đẩy ra khỏi NavMesh.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Knockback : MonoBehaviour
    {
        [Tooltip("Kháng bật lùi 0..1 (boss, quái Tank).")]
        [SerializeField, Range(0f, 1f)] private float _resistance;
        [SerializeField, Min(0.1f)] private float _damping = 10f;

        private PlayerController _player;
        private CharacterController _characterController;
        private UnityEngine.AI.NavMeshAgent _agent;
        private Vector3 _velocity;

        public float Resistance { get => _resistance; set => _resistance = Mathf.Clamp01(value); }
        public bool IsMoving => _velocity.sqrMagnitude > 0.01f;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _characterController = GetComponent<CharacterController>();
            _agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        }

        public void Apply(Vector3 direction, float speed)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f || speed <= 0f) return;
            Vector3 v = direction.normalized * (speed * (1f - _resistance));
            if (_player != null) _player.AddExternalVelocity(v);
            else _velocity += v;
        }

        private void Update()
        {
            if (_player != null || _velocity.sqrMagnitude < 0.0001f) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 delta = _velocity * dt;
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh) _agent.Move(delta); // giữ quái trên NavMesh
            else if (_characterController != null && _characterController.enabled) _characterController.Move(delta);
            else transform.position += delta;
            _velocity *= Mathf.Exp(-_damping * dt);
        }

        public void Clear() => _velocity = Vector3.zero;
    }
}
