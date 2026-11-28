using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    public delegate void HitHandler(Hurtbox target, in DamageInfo info, in DamageResult result);

    /// <summary>
    /// Vùng gây sát thương của một đòn đánh (TDD mục 4): chỉ "bật" trong vài khung hình của đòn,
    /// mỗi khung hình quét bằng <see cref="Physics.OverlapSphereNonAlloc"/> (không cấp phát bộ nhớ),
    /// nhớ danh sách đã trúng để một đòn không trúng cùng mục tiêu hai lần.
    /// Hình dạng: hình cầu bán kính <see cref="_radius"/>, có thể giới hạn thành vòng cung
    /// <see cref="_arcAngle"/> độ phía trước (Kiếm Sĩ: 2 m, 120°).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Hitbox : MonoBehaviour
    {
        private const int BufferSize = 64;
        private static readonly Collider[] s_buffer = new Collider[BufferSize];

        [SerializeField, Min(0.05f)] private float _radius = 2f;
        [Tooltip("Góc vòng cung phía trước (độ). 360 = toàn vòng.")]
        [SerializeField, Range(1f, 360f)] private float _arcAngle = 120f;
        [Tooltip("Tâm quét, tính theo tọa độ cục bộ.")]
        [SerializeField] private Vector3 _localCenter = new(0f, 1f, 0f);
        [SerializeField] private LayerMask _targetLayers = PhysicsLayers.EnemyHurtboxMask;
        [SerializeField, Min(1)] private int _maxTargets = 16;

        private readonly HashSet<Health> _alreadyHit = new();
        private readonly List<Hurtbox> _pending = new(BufferSize);
        private DamageInfo _template;

        public event HitHandler Hit;

        public bool IsActive { get; private set; }
        public float Radius { get => _radius; set => _radius = Mathf.Max(0.05f, value); }
        public float ArcAngle { get => _arcAngle; set => _arcAngle = Mathf.Clamp(value, 1f, 360f); }
        public LayerMask TargetLayers { get => _targetLayers; set => _targetLayers = value; }
        public Vector3 WorldCenter => transform.TransformPoint(_localCenter);

        /// <summary>Bật hitbox với mẫu sát thương của đòn; quét ngay lập tức.</summary>
        public void Begin(in DamageInfo template)
        {
            _template = template;
            _alreadyHit.Clear();
            IsActive = true;
            Sweep();
        }

        public void End() => IsActive = false;

        private void Update()
        {
            if (IsActive) Sweep();
        }

        /// <summary>Quét một lần; trả về số mục tiêu mới trúng.</summary>
        public int Sweep()
        {
            Vector3 center = WorldCenter;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            float halfArc = _arcAngle * 0.5f;

            int count = Physics.OverlapSphereNonAlloc(center, _radius, s_buffer, _targetLayers, QueryTriggerInteraction.Collide);
            _pending.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider col = s_buffer[i];
                s_buffer[i] = null;
                if (!col.TryGetComponent(out Hurtbox hurtbox)) continue;

                Health health = hurtbox.Health;
                if (health == null || health.IsDead || _alreadyHit.Contains(health)) continue;
                if (health.Team == _template.SourceTeam && health.Team != Team.Neutral) continue; // không đánh đồng đội

                if (_arcAngle < 359.9f)
                {
                    Vector3 to = col.bounds.center - center;
                    to.y = 0f;
                    if (to.sqrMagnitude > 0.0001f && Vector3.Angle(forward, to) > halfArc) continue;
                }

                _alreadyHit.Add(health);
                _pending.Add(hurtbox);
                if (_alreadyHit.Count >= _maxTargets) break;
            }

            // Gây sát thương sau khi quét xong: callback (vật phẩm, kỹ năng) có thể quét tiếp mà không làm hỏng bộ đệm.
            for (int i = 0; i < _pending.Count; i++)
            {
                Hurtbox hurtbox = _pending[i];
                DamageInfo info = _template;
                Vector3 to = hurtbox.transform.position - transform.position;
                to.y = 0f;
                info.Direction = to.sqrMagnitude > 0.0001f ? to.normalized : forward.normalized;
                info.HitPoint = hurtbox.GetComponent<Collider>().ClosestPoint(center);

                DamageResult result = hurtbox.ReceiveHit(info);
                Hit?.Invoke(hurtbox, info, result);
            }
            return _pending.Count;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsActive ? new Color(1f, 0.2f, 0.2f, 0.9f) : new Color(1f, 0.6f, 0.1f, 0.6f);
            Vector3 c = WorldCenter;
            if (_arcAngle >= 359.9f)
            {
                Gizmos.DrawWireSphere(c, _radius);
                return;
            }
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            const int segments = 24;
            Vector3 prev = c;
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(-_arcAngle * 0.5f, _arcAngle * 0.5f, i / (float)segments);
                Vector3 p = c + Quaternion.Euler(0f, a, 0f) * fwd * _radius;
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
            Gizmos.DrawLine(prev, c);
        }
#endif
    }
}
