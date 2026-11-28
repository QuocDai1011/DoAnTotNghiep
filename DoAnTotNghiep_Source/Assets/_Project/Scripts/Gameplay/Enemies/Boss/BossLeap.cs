using System;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Cú nhảy đập dùng chung cho Vua Slime và slime con phase 2: báo trước (vòng đỏ ở chỗ rơi, thân bẹp xuống) →
    /// nhảy theo đường cong (NavMeshAgent.Move, không qua tường) → đáp đất gây sát thương vùng, gọi <see cref="Landed"/>.
    /// Lớp C# thường, chủ sở hữu gọi <see cref="Update"/> mỗi khung hình.
    /// </summary>
    public sealed class BossLeap
    {
        private enum Phase { None, Windup, Air, Recover }

        private readonly Transform _owner;
        private readonly NavMeshAgent _agent;
        private readonly EnemyVisual _visual;
        private readonly GameObject _telegraphPrefab;

        private Phase _phase;
        private float _timer;
        private Vector3 _start, _end;
        private GroundTelegraph _telegraph;
        private Func<Vector3> _trackTarget;

        public float Windup = 0.7f, AirTime = 0.7f, Recover = 0.4f, Height = 3f, Radius = 2.5f, MaxDistance = 12f;
        public bool ShowTelegraph = true;
        public bool IsRunning => _phase != Phase.None;
        /// <summary>Đáp đất tại điểm (để gây sát thương, tạo sóng chấn...).</summary>
        public event Action<Vector3> Landed;

        public BossLeap(Transform owner, NavMeshAgent agent, EnemyVisual visual, GameObject telegraphPrefab)
        {
            _owner = owner;
            _agent = agent;
            _visual = visual;
            _telegraphPrefab = telegraphPrefab;
        }

        /// <param name="trackTarget">Điểm rơi bám theo mục tiêu trong 70% đầu lúc báo trước (null: cố định).</param>
        public void Start(Vector3 target, Func<Vector3> trackTarget = null)
        {
            _trackTarget = trackTarget;
            _end = Clamp(target);
            _phase = Phase.Windup;
            _timer = 0f;
            if (ShowTelegraph) _telegraph = GroundTelegraph.Spawn(_telegraphPrefab, _end, Radius);
        }

        public void Cancel()
        {
            _phase = Phase.None;
            if (_visual != null) { _visual.SetTelegraph(0f); _visual.SetAir(0f, 0f); }
            HideTelegraph();
        }

        public void Update(float dt)
        {
            if (_phase == Phase.None) return;
            _timer += dt;
            switch (_phase)
            {
                case Phase.Windup:
                {
                    float t = Mathf.Clamp01(_timer / Windup);
                    if (t < 0.7f && _trackTarget != null) _end = Clamp(_trackTarget());
                    if (_telegraph != null) _telegraph.Show(_end, Radius, t);
                    if (_visual != null) _visual.SetTelegraph(t);
                    Vector3 d = _end - _owner.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) _owner.rotation = Quaternion.RotateTowards(_owner.rotation, Quaternion.LookRotation(d), 540f * dt);
                    if (_timer >= Windup)
                    {
                        _phase = Phase.Air;
                        _timer = 0f;
                        _start = _owner.position;
                        if (_visual != null) _visual.SetTelegraph(0f);
                    }
                    break;
                }
                case Phase.Air:
                {
                    float t = Mathf.Clamp01(_timer / AirTime);
                    Vector3 desired = Vector3.Lerp(_start, _end, t);
                    Vector3 delta = desired - _owner.position;
                    delta.y = 0f;
                    if (_agent != null && _agent.enabled && _agent.isOnNavMesh) _agent.Move(delta);
                    else _owner.position += delta;
                    if (_visual != null) _visual.SetAir(4f * t * (1f - t) * Height, 1f - Mathf.Abs(2f * t - 1f));
                    if (_telegraph != null) _telegraph.Show(_end, Radius, 1f);
                    if (_timer >= AirTime)
                    {
                        if (_visual != null) _visual.SetAir(0f, 0f);
                        HideTelegraph();
                        _phase = Phase.Recover;
                        _timer = 0f;
                        CameraShake.Shake(Mathf.Clamp(Radius * 0.3f, 0.3f, 1f));
                        Landed?.Invoke(_owner.position);
                    }
                    break;
                }
                case Phase.Recover:
                    if (_timer >= Recover) _phase = Phase.None;
                    break;
            }
        }

        private Vector3 Clamp(Vector3 target)
        {
            Vector3 from = _owner.position;
            Vector3 d = target - from;
            d.y = 0f;
            if (d.magnitude > MaxDistance) target = from + d.normalized * MaxDistance;
            if (NavMesh.Raycast(from, target, out NavMeshHit hit, NavMesh.AllAreas)) target = hit.position;
            target.y = from.y;
            return target;
        }

        private void HideTelegraph()
        {
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
        }

        /// <summary>Gây sát thương cho người chơi trong vùng đáp.</summary>
        public static void DamagePlayersAround(Vector3 center, float radius, in DamageInfo template) =>
            AreaDamage.Apply(center, radius, template, PhysicsLayers.PlayerHurtboxMask);
    }
}
