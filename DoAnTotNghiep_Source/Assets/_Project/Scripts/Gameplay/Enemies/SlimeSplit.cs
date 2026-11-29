using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Slime Mốc chết thì tách đôi thành 2 slime nhỏ (GDD mục 5). Slime con lấy từ pool,
    /// văng ra hai bên, xuất hiện nhanh hơn (0,3 s) và được đăng ký vào cùng nhóm (phòng)
    /// nên phòng chỉ mở cửa khi đã hạ cả slime con.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain))]
    public sealed class SlimeSplit : MonoBehaviour
    {
        [SerializeField] private EnemyBrain _childPrefab;
        [SerializeField, Min(1)] private int _count = 2;
        [SerializeField] private float _spread = 0.7f;
        [SerializeField] private float _childSpawnDuration = 0.3f;
        [SerializeField] private float _popSpeed = 5f;

        private EnemyBrain _brain;
        private Health _health;

        public EnemyBrain ChildPrefab => _childPrefab;
        public int Count => _count;

        /// <summary>Lần chết kế tiếp không tách (boss chết kéo quái triệu hồi tan theo – không để lại slime con).</summary>
        public bool SuppressNextSplit { get; set; }

        private void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _health = GetComponent<Health>();
        }

        private void OnEnable() => _health.Died += OnDied;
        private void OnDisable() => _health.Died -= OnDied;

        private void OnDied(Health _)
        {
            if (SuppressNextSplit) { SuppressNextSplit = false; return; }
            if (_childPrefab == null) return;
            if (!NetGate.IsAuthority) return; // co-op: slime con do Master sinh, ảnh chụp phòng gửi về
            Vector3 origin = transform.position;
            Vector3 side = transform.right;
            for (int i = 0; i < _count; i++)
            {
                // Chia đều các hướng quanh vòng tròn, bắt đầu từ bên phải (2 con: trái + phải).
                Vector3 dir = Quaternion.Euler(0f, 360f * i / _count, 0f) * side;

                Vector3 pos = origin + dir * _spread;
                if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 1f, NavMesh.AllAreas)) pos = hit.position;
                else pos = origin;

                EnemyBrain child = PoolService.Spawn(_childPrefab, pos, Quaternion.LookRotation(dir));
                child.Restart(_childSpawnDuration);
                child.Home = pos;
                _brain.Group?.Register(child);
                if (child.TryGetComponent(out Knockback kb)) kb.Apply(dir, _popSpeed);
            }
        }
    }
}
