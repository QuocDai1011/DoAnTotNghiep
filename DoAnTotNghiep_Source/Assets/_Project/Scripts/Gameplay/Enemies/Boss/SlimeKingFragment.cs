using MushroomHollow.Gameplay.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Một trong 3 slime vừa của Vua Slime phase 2. Không có máu riêng: hurtbox trỏ về Health của boss
    /// (dùng chung thanh máu, quyết định 8). Tự đuổi theo mục tiêu và nhảy đập; khi boss ra lệnh thì nhảy về giữa phòng nhập lại.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class SlimeKingFragment : MonoBehaviour
    {
        [SerializeField] private Hurtbox _hurtbox;
        [SerializeField] private float _attackRange = 4f;
        [SerializeField] private float _attackCooldown = 2.2f;
        [SerializeField] private float _damage = 12f;
        [SerializeField] private float _moveSpeed = 3.6f;

        private NavMeshAgent _agent;
        private EnemyVisual _visual;
        private BossLeap _leap;
        private float _nextAttack;
        private bool _merging;
        private SlimeKingBoss _boss;

        public bool IsBusy => _leap != null && _leap.IsRunning;
        /// <summary>Co-op: máy không phải Master – không tự đi/đánh, vị trí do ảnh chụp phòng đặt.</summary>
        public bool IsPuppet { get; private set; }

        public void SetPuppet(bool on)
        {
            IsPuppet = on;
            if (_agent == null) _agent = GetComponent<NavMeshAgent>();
            if (on) { _leap?.Cancel(); if (_agent.enabled) _agent.enabled = false; }
            else if (!_agent.enabled && gameObject.activeInHierarchy) { _agent.enabled = true; if (_agent.isOnNavMesh) _agent.Warp(transform.position); }
        }
        public bool Merging => _merging;
        public Hurtbox Hurtbox => _hurtbox;

        public void Init(SlimeKingBoss boss, Health sharedHealth, GameObject telegraphPrefab)
        {
            _boss = boss;
            _agent = GetComponent<NavMeshAgent>();
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_hurtbox == null) _hurtbox = GetComponentInChildren<Hurtbox>();
            _hurtbox.SetHealth(sharedHealth);
            // Prefab để agent tắt sẵn (tạo ra lúc chưa đặt đúng chỗ không báo lỗi NavMesh).
            if (!_agent.enabled && !IsPuppet) _agent.enabled = true;
            if (_agent.enabled && _agent.isOnNavMesh) _agent.Warp(transform.position);
            _agent.speed = _moveSpeed;
            _leap = new BossLeap(transform, _agent, _visual, telegraphPrefab)
            {
                Windup = 0.55f, AirTime = 0.5f, Recover = 0.35f, Height = 1.6f, Radius = 1.3f, MaxDistance = 5f,
            };
            _leap.Landed += OnLanded;
            _nextAttack = Time.time + Random.Range(0.8f, 1.8f);
            _merging = false;
        }

        /// <summary>Boss gọi: nhảy về điểm nhập lại (không có vòng báo trước, không gây sát thương).</summary>
        public void LeapTo(Vector3 point)
        {
            _merging = true;
            _leap.Cancel();
            _leap.ShowTelegraph = false;
            _leap.Start(point);
        }

        public void Release()
        {
            _merging = false;
            _leap.ShowTelegraph = true;
            _nextAttack = Time.time + Random.Range(0.6f, 1.4f);
        }

        private void OnLanded(Vector3 at)
        {
            if (_merging) return;
            BossLeap.DamagePlayersAround(at, _leap.Radius, MakeDamage());
        }

        private DamageInfo MakeDamage() => new()
        {
            Source = _boss != null ? _boss.gameObject : gameObject,
            SourceTeam = Team.Enemy,
            BaseDamage = _damage,
            CritMultiplier = 1f,
            Knockback = 6f,
        };

        private void Update()
        {
            if (_leap == null || IsPuppet) return;
            _leap.Update(Time.deltaTime);
            if (_merging || _leap.IsRunning || _boss == null || !_agent.isOnNavMesh) return;

            Health target = _boss.Target;
            if (target == null) { _agent.isStopped = true; return; }
            Vector3 d = target.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= _attackRange && Time.time >= _nextAttack)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
                _nextAttack = Time.time + _attackCooldown;
                _leap.Start(target.transform.position, () => target != null ? target.transform.position : transform.position);
                return;
            }
            _agent.isStopped = false;
            _agent.stoppingDistance = 1.5f;
            _agent.SetDestination(target.transform.position);
        }

        private void OnDisable() => _leap?.Cancel();
    }
}
