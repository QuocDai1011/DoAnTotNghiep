using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn đặc trưng của Bọ Cánh Cứng (GDD mục 5): gồng 1 s (rung, vệt đỏ báo hướng húc), rồi húc thẳng
    /// <see cref="_distance"/> m, trúng thì bật lùi mạnh. Dừng ngay khi đâm vào tường. Khóa hướng ở 30% cuối lúc gồng để né được.
    /// </summary>
    public sealed class BeetleChargeAttack : EnemyAttack
    {
        private enum Phase { None, Windup, Charge, Recover }

        [SerializeField] private Hitbox _hitbox;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private float _windup = 1f;
        [SerializeField] private float _distance = 8f;
        [SerializeField] private float _speed = 14f;
        [SerializeField] private float _recover = 0.6f;
        [SerializeField] private float _knockback = 14f;
        [SerializeField] private float _laneWidth = 1.4f;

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
            if (_hitbox != null) { _hitbox.ArcAngle = 140f; _hitbox.TargetLayers = PhysicsLayers.PlayerHurtboxMask; }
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
                    if (_visual != null) _visual.SetTelegraph(t);
                    ShowLane(t);
                    if (_timer >= _windup)
                    {
                        _phase = Phase.Charge;
                        _timer = 0f;
                        _travelled = 0f;
                        if (_visual != null) _visual.SetTelegraph(0f);
                        HideTelegraph();
                        if (_hitbox != null) _hitbox.Begin(MakeDamage(_knockback));
                    }
                    break;
                }
                case Phase.Charge:
                {
                    float step = _speed * dt;
                    Vector3 before = transform.position;
                    if (_agent != null && _agent.isOnNavMesh) _agent.Move(_dir * step);
                    else transform.position += _dir * step;
                    float moved = (transform.position - before).magnitude;
                    _travelled += moved;
                    bool blocked = moved < step * 0.3f; // đâm tường / mép NavMesh
                    if (_travelled >= _distance || blocked)
                    {
                        if (blocked) CameraShake.Shake(0.4f);
                        if (_hitbox != null) _hitbox.End();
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
            // Vòng báo trước kéo dài thành dải (đĩa scale không đều) dọc hướng húc.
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
            if (_visual != null) _visual.SetTelegraph(0f);
            HideTelegraph();
        }

        private void OnDisable() => Cleanup();
    }
}
