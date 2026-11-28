using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn đặc trưng của Slime Mốc (GDD mục 5): bật nhảy vào người chơi.
    /// 1) Báo trước <see cref="_windup"/> s: thân bẹp xuống, vòng đỏ hiện ở chỗ sẽ rơi (bám theo người chơi).
    /// 2) Nhảy <see cref="_leapDuration"/> s theo đường cong; nửa sau cú nhảy bật hitbox tròn quanh thân.
    /// 3) Hồi sức ngắn sau khi đáp.
    /// Di chuyển bằng NavMeshAgent.Move nên không nhảy xuyên tường hay ra ngoài NavMesh.
    /// </summary>
    public sealed class SlimeLeapAttack : EnemyAttack
    {
        private enum Phase { None, Windup, Leap, Recover }

        [SerializeField] private Hitbox _hitbox;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField, Min(0.05f)] private float _windup = 0.5f;
        [SerializeField, Min(0.05f)] private float _leapDuration = 0.42f;
        [SerializeField, Min(0f)] private float _recover = 0.3f;
        [SerializeField] private float _leapHeight = 1.1f;
        [SerializeField] private float _maxLeapDistance = 4.5f;
        [Tooltip("Rơi xa hơn vị trí mục tiêu một chút để người chơi đứng yên chắc chắn bị trúng.")]
        [SerializeField] private float _overshoot = 0.3f;
        [Tooltip("Hitbox bật từ phần này của cú nhảy tới khi đáp.")]
        [SerializeField, Range(0f, 1f)] private float _activeFrom = 0.55f;
        [SerializeField] private float _hitRadius = 0.9f;
        [SerializeField] private float _knockback = 7f;

        private Phase _phase;
        private float _timer;
        private Vector3 _start, _end;
        private GroundTelegraph _telegraph;
        private NavMeshAgent _agent;
        private EnemyVisual _visual;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_hitbox != null)
            {
                _hitbox.Radius = _hitRadius;
                _hitbox.ArcAngle = 360f;
                _hitbox.TargetLayers = PhysicsLayers.PlayerHurtboxMask;
            }
            if (_telegraphPrefab != null) Core.PoolService.Prewarm(_telegraphPrefab, 1);
        }

        protected override void OnBegin()
        {
            _phase = Phase.Windup;
            _timer = 0f;
            _end = ComputeLanding();
            _telegraph = GroundTelegraph.Spawn(_telegraphPrefab, _end, _hitRadius);
        }

        protected override void OnCancel() => Cleanup();

        private void Update()
        {
            if (_phase == Phase.None) return;
            float dt = Time.deltaTime;
            _timer += dt;

            switch (_phase)
            {
                case Phase.Windup:
                {
                    float t = Mathf.Clamp01(_timer / _windup);
                    // Trong 70% đầu, điểm rơi bám theo người chơi; 30% cuối khóa lại để người chơi kịp né.
                    if (t < 0.7f) _end = ComputeLanding();
                    if (_telegraph != null) _telegraph.Show(_end, _hitRadius, t);
                    if (_visual != null) _visual.SetTelegraph(t);
                    FaceTowards(_end);
                    if (_timer >= _windup)
                    {
                        _phase = Phase.Leap;
                        _timer = 0f;
                        _start = transform.position;
                        if (_visual != null) _visual.SetTelegraph(0f);
                    }
                    break;
                }
                case Phase.Leap:
                {
                    float t = Mathf.Clamp01(_timer / _leapDuration);
                    Vector3 desired = Vector3.Lerp(_start, _end, t);
                    Vector3 delta = desired - transform.position;
                    delta.y = 0f;
                    if (_agent != null && _agent.isOnNavMesh) _agent.Move(delta);
                    else transform.position += delta;

                    float h = 4f * t * (1f - t) * _leapHeight;
                    if (_visual != null) _visual.SetAir(h, 1f - Mathf.Abs(2f * t - 1f));
                    if (_telegraph != null) _telegraph.Show(_end, _hitRadius, 1f);

                    if (_hitbox != null && t >= _activeFrom && !_hitbox.IsActive) _hitbox.Begin(MakeDamage(_knockback));
                    if (_timer >= _leapDuration)
                    {
                        if (_hitbox != null && !_hitbox.IsActive) _hitbox.Begin(MakeDamage(_knockback));
                        if (_hitbox != null) { _hitbox.Sweep(); _hitbox.End(); }
                        if (_visual != null) _visual.SetAir(0f, 0f);
                        HideTelegraph();
                        _phase = Phase.Recover;
                        _timer = 0f;
                    }
                    break;
                }
                case Phase.Recover:
                    if (_timer >= _recover)
                    {
                        _phase = Phase.None;
                        Finish();
                    }
                    break;
            }
        }

        private Vector3 ComputeLanding()
        {
            Vector3 from = transform.position;
            Vector3 to = Target != null ? Target.transform.position : from + transform.forward * 2f;
            Vector3 d = to - from;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 0.01f) return from;
            float leap = Mathf.Min(dist + _overshoot, _maxLeapDistance);
            Vector3 end = from + d / dist * leap;
            // Không nhảy qua tường: cắt điểm rơi tại chỗ NavMesh bị chặn.
            if (NavMesh.Raycast(from, end, out NavMeshHit hit, NavMesh.AllAreas)) end = hit.position;
            end.y = from.y;
            return end;
        }

        private void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 720f * Time.deltaTime);
        }

        private void HideTelegraph()
        {
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
        }

        private void Cleanup()
        {
            _phase = Phase.None;
            if (_hitbox != null) _hitbox.End();
            if (_visual != null) { _visual.SetTelegraph(0f); _visual.SetAir(0f, 0f); }
            HideTelegraph();
        }

        private void OnDisable() => Cleanup();
    }
}
