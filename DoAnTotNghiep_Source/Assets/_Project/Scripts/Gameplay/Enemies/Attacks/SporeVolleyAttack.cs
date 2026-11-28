using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn đặc trưng của Nấm Phun Bào Tử (GDD mục 5): phun 3 quả cầu độc hình quạt,
    /// mỗi quả để lại vũng độc 3 s khi chạm người chơi, tường hoặc bay hết tầm.
    /// Báo trước: mũ nấm phồng lên và rung trong <see cref="_windup"/> s.
    /// </summary>
    public sealed class SporeVolleyAttack : EnemyAttack
    {
        private enum Phase { None, Windup, Recover }

        [SerializeField] private EnemyProjectile _projectilePrefab;
        [SerializeField] private Transform _muzzle;
        [SerializeField, Min(1)] private int _count = 3;
        [Tooltip("Góc giữa hai quả cầu cạnh nhau (độ).")]
        [SerializeField] private float _spreadAngle = 18f;
        [SerializeField, Min(0.05f)] private float _windup = 0.6f;
        [SerializeField, Min(0f)] private float _recover = 0.35f;
        [SerializeField] private float _projectileSpeed = 6f;
        [SerializeField] private float _projectileRange = 10f;
        [SerializeField] private float _knockback = 3f;

        private Phase _phase;
        private float _timer;
        private EnemyVisual _visual;

        private void Awake()
        {
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_projectilePrefab != null) PoolService.Prewarm(_projectilePrefab.gameObject, _count * 2);
        }

        protected override void OnBegin()
        {
            _phase = Phase.Windup;
            _timer = 0f;
        }

        protected override void OnCancel()
        {
            _phase = Phase.None;
            if (_visual != null) _visual.SetTelegraph(0f);
        }

        private void Update()
        {
            if (_phase == Phase.None) return;
            _timer += Time.deltaTime;

            if (_phase == Phase.Windup)
            {
                if (_visual != null) _visual.SetTelegraph(Mathf.Clamp01(_timer / _windup));
                Vector3 d = FlatDirectionToTarget();
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 540f * Time.deltaTime);
                if (_timer >= _windup)
                {
                    if (_visual != null) _visual.SetTelegraph(0f);
                    Fire(FlatDirectionToTarget());
                    _phase = Phase.Recover;
                    _timer = 0f;
                }
            }
            else if (_timer >= _recover)
            {
                _phase = Phase.None;
                Finish();
            }
        }

        private void Fire(Vector3 forward)
        {
            if (_projectilePrefab == null) return;
            Vector3 origin = _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 0.4f + forward * 0.4f;
            float groundY = transform.position.y;
            DamageInfo template = MakeDamage(_knockback);
            template.Type = DamageType.Poison;

            float start = -_spreadAngle * (_count - 1) * 0.5f;
            for (int i = 0; i < _count; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, start + _spreadAngle * i, 0f) * forward;
                EnemyProjectile p = PoolService.Spawn(_projectilePrefab, origin, Quaternion.LookRotation(dir));
                p.Launch(dir, _projectileSpeed, _projectileRange, groundY, template);
            }
        }

        private void OnDisable() => OnCancel();
    }
}
