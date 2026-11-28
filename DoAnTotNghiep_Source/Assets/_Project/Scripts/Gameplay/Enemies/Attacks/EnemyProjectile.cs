using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đạn chậm của quái (lấy từ pool). Mỗi khung hình: SphereCast tới vị trí mới để không xuyên tường,
    /// OverlapSphereNonAlloc tìm hurtbox người chơi. Người chơi đang bất tử (lướt né) thì đạn bay xuyên qua.
    /// Khi nổ có thể để lại một vùng nguy hiểm (<see cref="_impactZonePrefab"/>) trên mặt đất.
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour, IPoolable
    {
        private static readonly Collider[] s_hits = new Collider[8];

        [SerializeField] private float _radius = 0.25f;
        [SerializeField] private DamageZone _impactZonePrefab;
        [SerializeField] private LayerMask _targetLayers = PhysicsLayers.PlayerHurtboxMask;
        [SerializeField] private LayerMask _obstacleLayers = 1 << PhysicsLayers.Environment;
        [Tooltip("Trúng thì làm chậm (0..1, tơ nhện của Nhện Pha Lê). 0 = không.")]
        [SerializeField, Range(0f, 1f)] private float _slowOnHit;
        [SerializeField, Min(0f)] private float _slowDuration = 2.5f;

        private Vector3 _direction;
        private float _speed, _remaining, _groundY;
        private DamageInfo _damage;
        private bool _flying;

        private void Awake()
        {
            if (_impactZonePrefab != null) PoolService.Prewarm(_impactZonePrefab.gameObject, 3);
        }

        public void Launch(Vector3 direction, float speed, float range, float groundY, in DamageInfo damage)
        {
            _direction = direction.normalized;
            _speed = speed;
            _remaining = range;
            _groundY = groundY;
            _damage = damage;
            _flying = true;
        }

        private void Update()
        {
            if (!_flying) return;
            float step = _speed * Time.deltaTime;
            if (step <= 0f) return;

            if (Physics.SphereCast(transform.position, _radius, _direction, out RaycastHit wall, step, _obstacleLayers, QueryTriggerInteraction.Ignore))
            {
                transform.position += _direction * wall.distance;
                Impact();
                return;
            }

            transform.position += _direction * step;
            _remaining -= step;

            int n = Physics.OverlapSphereNonAlloc(transform.position, _radius, s_hits, _targetLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider col = s_hits[i];
                s_hits[i] = null;
                if (!_flying || !col.TryGetComponent(out Hurtbox hurtbox)) continue;
                if (hurtbox.Health == null || hurtbox.Health.IsDead || hurtbox.Team == _damage.SourceTeam) continue;

                DamageInfo info = _damage;
                info.Direction = _direction;
                info.HitPoint = transform.position;
                DamageResult result = hurtbox.ReceiveHit(info);
                if (!result.Blocked && _slowOnHit > 0f && hurtbox.Health.TryGetComponent(out StatusEffectHandler status))
                    status.Apply(StatusType.Slow, _slowDuration, _damage.Source, _slowOnHit);
                if (result.Parried) { _flying = false; PoolService.Release(gameObject); } // bị khiên đỡ đúng lúc: hủy đạn
                else if (!result.Blocked) Impact();
            }

            if (_flying && _remaining <= 0f) Impact();
        }

        private void Impact()
        {
            _flying = false;
            if (_impactZonePrefab != null)
            {
                Vector3 p = transform.position;
                p.y = _groundY;
                DamageZone zone = PoolService.Spawn(_impactZonePrefab, p, Quaternion.identity);
                zone.Activate(_damage.Source, _damage.SourceTeam);
            }
            PoolService.Release(gameObject);
        }

        void IPoolable.OnSpawned() => _flying = false;
        void IPoolable.OnDespawned() => _flying = false;
    }
}
