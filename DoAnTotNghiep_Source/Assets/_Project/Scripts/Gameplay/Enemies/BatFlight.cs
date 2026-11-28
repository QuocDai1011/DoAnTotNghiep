using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Dơi Đêm bay theo hình sóng (GDD mục 5): khi đang di chuyển, đẩy ngang qua lại theo hàm sin
    /// vuông góc với hướng bay. NavMeshAgent.Move nên không bay xuyên tường. Không chạy lúc đang ra đòn.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class BatFlight : MonoBehaviour
    {
        [Tooltip("Tốc độ đẩy ngang tối đa (m/s).")]
        [SerializeField] private float _weaveSpeed = 2.4f;
        [Tooltip("Số lần đổi hướng mỗi giây.")]
        [SerializeField] private float _weaveFrequency = 0.9f;

        private NavMeshAgent _agent;
        private EnemyBrain _brain;
        private float _phase;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _brain = GetComponent<EnemyBrain>();
            _phase = Random.value * Mathf.PI * 2f;
        }

        private void Update()
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
            if (_brain != null && (_brain.IsDead || (_brain.Attack != null && _brain.Attack.IsRunning))) return;
            Vector3 v = _agent.velocity;
            v.y = 0f;
            if (v.sqrMagnitude < 0.25f) return;
            float dt = Time.deltaTime;
            _phase += dt * _weaveFrequency * Mathf.PI * 2f;
            Vector3 side = Vector3.Cross(Vector3.up, v.normalized);
            _agent.Move(side * (Mathf.Sin(_phase) * _weaveSpeed * dt));
        }
    }
}
