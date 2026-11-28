using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn của Pháp Sư Pha Lê (Support, GDD mục 5): ưu tiên tạo khiên pha lê hấp thụ <see cref="_shieldAmount"/> sát thương
    /// cho đồng minh đang mất máu nhiều nhất trong <see cref="_allyRange"/> m (không cho chính mình, khiên mỗi 8 s).
    /// Không có ai để che thì bắn một mảnh pha lê chậm về phía người chơi.
    /// Cả hai đều có báo trước: pháp sư phồng lên, đồng minh được chọn hiện vòng xanh dưới chân.
    /// </summary>
    public sealed class CrystalShieldAttack : EnemyAttack
    {
        private enum Mode { None, Shield, Shard }

        [Header("Khiên")]
        [SerializeField] private int _shieldAmount = 40;
        [SerializeField] private float _shieldDuration = 6f;
        [SerializeField] private float _shieldCooldown = 8f;
        [SerializeField] private float _allyRange = 10f;
        [SerializeField] private float _castTime = 0.7f;
        [SerializeField] private ShieldBubble _bubblePrefab;
        [SerializeField] private GameObject _allyMarkerPrefab;

        [Header("Mảnh pha lê")]
        [SerializeField] private EnemyProjectile _shardPrefab;
        [SerializeField] private Transform _muzzle;
        [SerializeField] private float _shardWindup = 0.5f;
        [SerializeField] private float _shardSpeed = 9f;
        [SerializeField] private float _shardRange = 11f;
        [SerializeField] private float _recover = 0.4f;

        private Mode _mode;
        private float _timer, _nextShieldAt;
        private bool _released;
        private Health _ally;
        private EnemyVisual _visual;
        private GroundTelegraph _marker;

        /// <summary>Đồng minh vừa được che khiên (test, debug).</summary>
        public Health LastShielded { get; private set; }

        private void Awake()
        {
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_shardPrefab != null) PoolService.Prewarm(_shardPrefab.gameObject, 2);
            if (_bubblePrefab != null) PoolService.Prewarm(_bubblePrefab.gameObject, 2);
        }

        protected override void OnBegin()
        {
            _timer = 0f;
            _released = false;
            _ally = Time.time >= _nextShieldAt ? FindAlly() : null;
            _mode = _ally != null ? Mode.Shield : Mode.Shard;
            if (_mode == Mode.Shield)
            {
                _marker = GroundTelegraph.Spawn(_allyMarkerPrefab, _ally.transform.position, AllyRadius(_ally));
                FaceTowards(_ally.transform.position);
            }
        }

        protected override void OnCancel() => Cleanup();

        private void Update()
        {
            if (_mode == Mode.None) return;
            _timer += Time.deltaTime;
            float windup = _mode == Mode.Shield ? _castTime : _shardWindup;

            if (!_released)
            {
                float t = Mathf.Clamp01(_timer / windup);
                if (_visual != null) _visual.SetTelegraph(t);
                if (_mode == Mode.Shield)
                {
                    if (_ally == null || _ally.IsDead || !_ally.isActiveAndEnabled) { Cleanup(); Finish(); return; }
                    if (_marker != null) _marker.Show(_ally.transform.position, AllyRadius(_ally), t);
                }
                else if (Target != null) FaceTowards(Target.transform.position);
                if (_timer < windup) return;

                _released = true;
                if (_visual != null) _visual.SetTelegraph(0f);
                if (_mode == Mode.Shield) GrantShield();
                else FireShard();
            }

            if (_timer >= windup + _recover) { Cleanup(); Finish(); }
        }

        private void GrantShield()
        {
            HideMarker();
            if (_ally == null || _ally.IsDead) return;
            _ally.AddShield(_shieldAmount, _shieldDuration);
            ShieldBubble.Attach(_bubblePrefab, _ally, AllyRadius(_ally) + 0.25f);
            LastShielded = _ally;
            _nextShieldAt = Time.time + _shieldCooldown;
        }

        private void FireShard()
        {
            if (_shardPrefab == null) return;
            Vector3 dir = FlatDirectionToTarget();
            Vector3 origin = _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 1f + dir * 0.5f;
            EnemyProjectile p = PoolService.Spawn(_shardPrefab, origin, Quaternion.LookRotation(dir));
            p.Launch(dir, _shardSpeed, _shardRange, transform.position.y, MakeDamage(2f));
        }

        /// <summary>Đồng minh còn sống trong tầm, chưa có khiên, mất máu nhiều nhất (bằng nhau thì gần nhất).</summary>
        private Health FindAlly()
        {
            Health self = Brain != null ? Brain.Health : GetComponent<Health>();
            Health best = null;
            float bestHealth = 2f, bestDist = float.MaxValue;
            IReadOnlyList<Health> enemies = CombatRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health h = enemies[i];
                if (h == null || h == self || h.IsDead || h.Shield > 0) continue;
                if (h.TryGetComponent(out EnemyBrain b) && b.IsSpawning) continue;
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > _allyRange) continue;
                float hp = h.Normalized;
                if (hp < bestHealth - 0.001f || (Mathf.Abs(hp - bestHealth) <= 0.001f && dist < bestDist))
                {
                    best = h;
                    bestHealth = hp;
                    bestDist = dist;
                }
            }
            return best;
        }

        private static float AllyRadius(Health h) =>
            h.TryGetComponent(out NavMeshAgent a) ? Mathf.Max(0.6f, a.radius * 1.6f) : 0.9f;

        private void FaceTowards(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }

        private void HideMarker()
        {
            if (_marker != null) _marker.Hide();
            _marker = null;
        }

        private void Cleanup()
        {
            _mode = Mode.None;
            _ally = null;
            if (_visual != null) _visual.SetTelegraph(0f);
            HideMarker();
        }

        private void OnDisable() => Cleanup();
    }
}
