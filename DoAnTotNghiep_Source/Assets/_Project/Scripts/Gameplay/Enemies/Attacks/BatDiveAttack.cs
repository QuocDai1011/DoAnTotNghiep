using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn của Dơi Đêm (GDD mục 5): vút lên + rung cánh 0,5 s (dải đỏ báo hướng), rồi bổ nhào thẳng
    /// <see cref="_distance"/> m. Dơi ra theo nhóm 3 con với cùng nhịp hồi chiêu nên thường bổ nhào gần như cùng lúc.
    /// Hướng khóa ở 30% cuối lúc báo trước để người chơi lướt né kịp.
    /// </summary>
    public sealed class BatDiveAttack : EnemyAttack
    {
        private enum Phase { None, Windup, Dive, Recover }

        [SerializeField] private Hitbox _hitbox;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private float _windup = 0.5f;
        [SerializeField] private float _distance = 6f;
        [SerializeField] private float _speed = 13f;
        [SerializeField] private float _recover = 0.45f;
        [SerializeField] private float _knockback = 5f;
        [SerializeField] private float _laneWidth = 1f;
        [Tooltip("Độ cao vút lên lúc báo trước (m).")]
        [SerializeField] private float _rise = 0.7f;

        private Phase _phase;
        private float _timer, _travelled;
        private Vector3 _dir;
        private NavMeshAgent _agent;
        private EnemyVisual _visual;
        private GroundTelegraph _telegraph;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_hitbox != null) { _hitbox.ArcAngle = 360f; _hitbox.TargetLayers = PhysicsLayers.PlayerHurtboxMask; }
            if (_telegraphPrefab != null) Core.PoolService.Prewarm(_telegraphPrefab, 1);
        }

        protected override void OnBegin()
        {
            _phase = Phase.Windup;
            _timer = 0f;
            _dir = FlatDirectionToTarget();
            _telegraph = GroundTelegraph.Spawn(_telegraphPrefab, transform.position, 1f);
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
                    if (t < 0.7f) _dir = FlatDirectionToTarget();
                    transform.rotation = Quaternion.LookRotation(_dir);
                    if (_visual != null) { _visual.SetTelegraph(t); _visual.SetAir(_rise * t, 0f); }
                    ShowLane(t);
                    if (_timer >= _windup)
                    {
                        _phase = Phase.Dive;
                        _timer = 0f;
                        _travelled = 0f;
                        if (_visual != null) _visual.SetTelegraph(0f);
                        HideTelegraph();
                        if (_hitbox != null) _hitbox.Begin(MakeDamage(_knockback));
                    }
                    break;
                }
                case Phase.Dive:
                {
                    float step = _speed * dt;
                    Vector3 before = transform.position;
                    if (_agent != null && _agent.isOnNavMesh) _agent.Move(_dir * step);
                    else transform.position += _dir * step;
                    float moved = (transform.position - before).magnitude;
                    _travelled += moved;
                    float k = Mathf.Clamp01(_travelled / _distance);
                    if (_visual != null) _visual.SetAir(_rise * (1f - k), 1f - k); // lao xuống dần
                    if (_travelled >= _distance || moved < step * 0.3f)
                    {
                        if (_hitbox != null) _hitbox.End();
                        if (_visual != null) _visual.SetAir(0f, 0f);
                        _phase = Phase.Recover;
                        _timer = 0f;
                    }
                    break;
                }
                case Phase.Recover:
                    if (_timer >= _recover) { _phase = Phase.None; Finish(); }
                    break;
            }
        }

        private void ShowLane(float fill)
        {
            if (_telegraph == null) return;
            Vector3 center = transform.position + _dir * (_distance * 0.5f);
            _telegraph.Show(center, 1f, fill);
            _telegraph.transform.rotation = Quaternion.LookRotation(_dir);
            _telegraph.transform.localScale = new Vector3(_laneWidth * 0.5f, 1f, _distance * 0.5f);
        }

        private void HideTelegraph()
        {
            if (_telegraph == null) return;
            _telegraph.transform.localScale = Vector3.one;
            _telegraph.transform.rotation = Quaternion.identity;
            _telegraph.Hide();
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
