using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Giác quan của quái (TDD mục 5):
    /// - Phát hiện: người chơi trong bán kính (so bình phương khoảng cách, không cần căn bậc hai),
    ///   rồi Physics.Raycast kiểm tra tầm nhìn (bị tường che thì không thấy).
    /// - Chọn mục tiêu (co-op): điểm = 1/khoảng cách + 0,5 × aggro; chọn lại mỗi 1 s để không đổi liên tục.
    ///   aggro = phần máu của quái mà người đó gây ra gần đây (0..1, giảm dần theo thời gian).
    /// Duyệt <see cref="CombatRegistry.Players"/> nên không cấp phát bộ nhớ.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Perception : MonoBehaviour, ITauntable
    {
        private Health _forcedTarget;
        private float _forcedUntil;

        /// <summary>Khiêu khích (TDD mục 5): ghi đè toàn bộ việc chọn mục tiêu trong <paramref name="duration"/> giây.</summary>
        public void Taunt(Health taunter, float duration)
        {
            if (taunter == null || taunter.IsDead) return;
            _forcedTarget = taunter;
            _forcedUntil = Mathf.Max(_forcedUntil, Time.time + duration);
            Target = taunter;
        }

        public bool IsTaunted => _forcedTarget != null && Time.time < _forcedUntil && !_forcedTarget.IsDead;

        [SerializeField] private float _detectionRadius = 10f;
        [Tooltip("Đã có mục tiêu thì chỉ mất dấu khi xa hơn bán kính × hệ số này.")]
        [SerializeField, Min(1f)] private float _loseRadiusMultiplier = 1.6f;
        [SerializeField] private float _eyeHeight = 0.7f;
        [SerializeField, Min(0.1f)] private float _reselectInterval = 1f;
        [Tooltip("Thời gian để aggro giảm còn ~37% (s).")]
        [SerializeField, Min(0.1f)] private float _aggroDecayTime = 4f;

        private readonly Dictionary<Health, float> _aggro = new();
        private readonly List<Health> _aggroKeys = new();
        private float _nextReselect;

        public Health Target { get; private set; }
        public bool TargetVisible { get; private set; }
        public float DetectionRadius { get => _detectionRadius; set => _detectionRadius = Mathf.Max(1f, value); }

        public void ResetState()
        {
            Target = null;
            TargetVisible = false;
            _forcedTarget = null;
            _forcedUntil = 0f;
            _aggro.Clear();
            _nextReselect = 0f;
        }

        /// <summary>Gọi mỗi lần "suy nghĩ" của EnemyBrain (10 lần/giây).</summary>
        public void Tick(float now, float dt)
        {
            DecayAggro(dt);
            if (IsTaunted)
            {
                Target = _forcedTarget;
                TargetVisible = HasLineOfSight(Target);
                return;
            }
            _forcedTarget = null;

            if (Target != null && (Target.IsDead || !Target.isActiveAndEnabled)) Target = null;
            if (Target != null)
            {
                float lose = _detectionRadius * _loseRadiusMultiplier;
                if (FlatSqrDistance(Target.transform.position) > lose * lose) Target = null;
            }

            if (Target == null || now >= _nextReselect)
            {
                _nextReselect = now + _reselectInterval;
                Health best = PickBest();
                if (best != null) Target = best;
            }

            TargetVisible = Target != null && HasLineOfSight(Target);
        }

        /// <summary>Bị đánh: cộng aggro cho người đánh, và nhận ra họ ngay cả khi ngoài tầm nhìn.</summary>
        public void ReportDamage(Health attacker, int amount, int maxHealth)
        {
            if (attacker == null || attacker.Team != Team.Player) return;
            _aggro.TryGetValue(attacker, out float a);
            _aggro[attacker] = a + amount / (float)Mathf.Max(1, maxHealth);
            if (Target == null) Target = attacker;
        }

        public float AggroOf(Health player) => _aggro.TryGetValue(player, out float a) ? a : 0f;

        /// <summary>Điểm chọn mục tiêu (TDD mục 5). Tách riêng để test.</summary>
        public static float Score(float distance, float aggro) => 1f / Mathf.Max(0.5f, distance) + 0.5f * aggro;

        public bool HasLineOfSight(Health target)
        {
            Vector3 eye = transform.position + Vector3.up * _eyeHeight;
            Vector3 to = target.transform.position + Vector3.up * _eyeHeight - eye;
            float dist = to.magnitude;
            if (dist < 0.01f) return true;
            return !Physics.Raycast(eye, to / dist, dist, 1 << PhysicsLayers.Environment, QueryTriggerInteraction.Ignore);
        }

        private Health PickBest()
        {
            IReadOnlyList<Health> players = CombatRegistry.Players;
            float r2 = _detectionRadius * _detectionRadius;
            Health best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead) continue;
                float d2 = FlatSqrDistance(p.transform.position);
                bool isCurrent = p == Target;
                // Mục tiêu hiện tại vẫn được giữ trong bán kính mất dấu; người khác phải vào bán kính và thấy được.
                if (!isCurrent && (d2 > r2 || !HasLineOfSight(p))) continue;
                float score = Score(Mathf.Sqrt(d2), AggroOf(p));
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        private void DecayAggro(float dt)
        {
            if (_aggro.Count == 0 || dt <= 0f) return;
            float k = Mathf.Exp(-dt / _aggroDecayTime);
            _aggroKeys.Clear();
            _aggroKeys.AddRange(_aggro.Keys);
            foreach (Health key in _aggroKeys)
            {
                float v = _aggro[key] * k;
                if (v < 0.001f || key == null) _aggro.Remove(key);
                else _aggro[key] = v;
            }
        }

        private float FlatSqrDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.sqrMagnitude;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, _detectionRadius);
            if (Target != null)
            {
                Gizmos.color = TargetVisible ? Color.red : Color.gray;
                Gizmos.DrawLine(transform.position + Vector3.up * _eyeHeight, Target.transform.position + Vector3.up * _eyeHeight);
            }
        }
#endif
    }
}
