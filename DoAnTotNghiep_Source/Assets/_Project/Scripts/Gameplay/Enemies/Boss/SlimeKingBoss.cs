using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.AI.BT;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Boss 1 – Vua Slime Mốc (GDD mục 5, quyết định 8), điều khiển bằng Behavior Tree:
    /// - Phase 1: nhảy đập tạo sóng chấn; bắn 8 giọt nhớt quanh mình; còn lại đuổi theo mục tiêu.
    /// - Còn 30% máu: bất tử 0,5 s (rung, phồng to) rồi tách thành 3 slime vừa dùng chung thanh máu.
    /// - Phase 2: 3 slime tự đánh và bất tử (đánh trúng hiện "Miễn"); cứ 8 s nhảy về giữa phòng nhập lại
    ///   thành 1 khối trong 3 s – chỉ lúc đó mới bị thương – rồi tách ra.
    /// Co-op: đổi mục tiêu mỗi 8 s (Perception) hoặc khi bị khiêu khích.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class SlimeKingBoss : MonoBehaviour, IBossController, IDamageReducer, IStunnable, IPuppetBoss
    {
        public const string BossName = "Vua Slime Mốc";
        public const string BossId = "boss.slime_king";

        public string DisplayName => BossName;
        public string Id => BossId;
        public float[] PhaseThresholds => new[] { _phase2Threshold };

        [Header("Tham chiếu")]
        [SerializeField] private Transform _visualRoot;
        [SerializeField] private Collider _hurtboxCollider;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private BossShockwave _shockwavePrefab;
        [SerializeField] private Attacks.EnemyProjectile _globPrefab;
        [SerializeField] private SlimeKingFragment _fragmentPrefab;

        [Header("Phase 1")]
        [SerializeField] private float _moveSpeed = 2.6f;
        [SerializeField] private float _slamCooldown = 6.5f;
        [SerializeField] private float _slamDamage = 22f;
        [SerializeField] private float _shockwaveDamage = 14f;
        [SerializeField] private float _globCooldown = 5.5f;
        [SerializeField] private int _globCount = 8;
        [SerializeField] private float _globDamage = 10f;
        [SerializeField] private float _globSpeed = 7f;
        [SerializeField] private float _globRange = 10f;

        [Header("Phase 2")]
        [SerializeField, Range(0.05f, 0.95f)] private float _phase2Threshold = 0.3f;
        [SerializeField] private float _transitionInvulnerable = 0.5f;
        [SerializeField] private float _mergeInterval = 8f;
        [SerializeField] private float _mergedDuration = 3f;
        [SerializeField] private int _fragmentCount = 3;

        private NavMeshAgent _agent;
        private Health _health;
        private Invulnerability _invulnerable;
        private Perception _perception;
        private EnemyVisual _visual;
        private BossLeap _leap;
        private BehaviorTree _tree;
        private readonly List<SlimeKingFragment> _fragments = new();
        private Vector3 _home;
        private bool _active;
        private float _stunUntil;

        // Trạng thái phase 2
        private float _nextMergeAt;
        private float _mergedUntil;
        private bool _gathering;

        public int Phase { get; private set; } = 1;
        public bool Merged { get; private set; }
        public bool IsActive => _active;
        public BehaviorTree Tree => _tree;
        public Health Health => _health;
        public Health Target => _perception != null ? _perception.Target : null;
        public IReadOnlyList<SlimeKingFragment> Fragments => _fragments;

        // ---------- Co-op (T17) ----------
        public const byte CueSlam = 1, CueGlobs = 2;

        /// <summary>Máy không phải Master: không chạy cây hành vi, chỉ diễn lại theo ảnh chụp + cue kỹ năng của Master.</summary>
        public bool IsPuppet { get; private set; }
        public bool PhaseFlag => Merged;

        /// <summary>Master ra kỹ năng (id, điểm, seed) – mạng gửi cho các máy khác diễn lại.</summary>
        public event System.Action<byte, Vector3, int> SkillCue;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<Health>();
            _invulnerable = GetComponent<Invulnerability>();
            _perception = GetComponent<Perception>();
            _visual = GetComponentInChildren<EnemyVisual>();
            _agent.speed = _moveSpeed;
            _leap = new BossLeap(transform, _agent, _visual, _telegraphPrefab) { Windup = 0.8f, AirTime = 0.75f, Height = 3f, Radius = 2.5f, MaxDistance = 12f };
            _leap.Landed += OnSlamLanded;
            if (_globPrefab != null) PoolService.Prewarm(_globPrefab.gameObject, _globCount);
            if (_shockwavePrefab != null) PoolService.Prewarm(_shockwavePrefab.gameObject, 1);
            _tree = BuildTree();
        }

        private void OnEnable()
        {
            _health.AddReducer(this);
            _health.Died += OnDied;
            _health.Parried += OnImmuneHit;
        }

        private void OnDisable()
        {
            _health.RemoveReducer(this);
            _health.Died -= OnDied;
            _health.Parried -= OnImmuneHit;
            _tree?.Unregister();
        }

        /// <summary>Bắt đầu trận (BossEncounter gọi sau đoạn mở màn).</summary>
        public void Activate()
        {
            _home = transform.position;
            _active = true;
            _agent.enabled = !IsPuppet;
            if (_visual != null) _visual.PlaySpawn(0.8f);
            _tree.Register();
        }

        // ===================== Behavior Tree =====================

        private BehaviorTree BuildTree()
        {
            var root = new Selector("Gốc",
                new Sequence("Đã chết",
                    new Condition("Hết máu?", () => _health.IsDead),
                    new ActionNode("Nằm im", _ => BtStatus.Running)),
                new Sequence("Bị choáng",
                    new Condition("Đang choáng?", () => Time.time < _stunUntil),
                    new ActionNode("Đứng yên", _ => { Stop(); return BtStatus.Running; })),
                new Sequence("Đổi phase",
                    new Condition("Phase 1 và máu ≤ 30%?", () => Phase == 1 && _health.Normalized <= _phase2Threshold),
                    new ActionNode("Gầm + bất tử 0,5 s → tách 3", TransitionTick, TransitionEnter)),
                new Sequence("Phase 2",
                    new Condition("Phase == 2?", () => Phase == 2),
                    new Selector("Phase 2: chọn",
                        new Sequence("Nhập lại",
                            new Condition("Đến lúc nhập?", () => Merged || _gathering || Time.time >= _nextMergeAt),
                            new ActionNode("Gom về giữa 3 s (bị thương)", MergeTick)),
                        new ActionNode("3 slime tự đánh (bất tử)", FragmentsTick))),
                new Selector("Phase 1",
                    new Cooldown("Hồi 6,5 s", _slamCooldown,
                        new Sequence("Nhảy đập",
                            new Condition("Mục tiêu trong 11 m?", () => Target != null && Distance(Target) <= 11f),
                            new ActionNode("Nhảy đập + sóng chấn", SlamTick, SlamEnter, () => _leap.Cancel())),
                        initialDelay: 1.5f),
                    new Cooldown("Hồi 5,5 s", _globCooldown,
                        new ActionNode("Bắn 8 giọt nhớt", GlobTick, GlobEnter, () => _visual?.SetTelegraph(0f)),
                        initialDelay: 3.5f),
                    new ActionNode("Đuổi theo", ChaseTick)));
            return new BehaviorTree(BossName, root);
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (IsPuppet) { _leap.Update(dt); return; }
            // Boss chỉ có một con nên cây chạy mỗi khung hình (đòn cần chính xác theo khung hình);
            // quái thường dùng FSM 10 lần/giây.
            if (!_health.IsDead && _perception != null) _perception.Tick(Time.time, dt);
            _tree.Tick(dt);
            _leap.Update(dt);
            if (Phase == 2 && !Merged) FollowFragments();
        }

        // ---------- Phase 1 ----------
        private BtStatus ChaseTick(float dt)
        {
            if (Target == null || !_agent.isOnNavMesh) { Stop(); return BtStatus.Running; }
            _agent.isStopped = false;
            _agent.stoppingDistance = 2.5f;
            _agent.SetDestination(Target.transform.position);
            return BtStatus.Running;
        }

        private void SlamEnter()
        {
            Stop();
            Health t = Target;
            _leap.Start(t.transform.position, () => t != null ? t.transform.position : transform.position);
            SkillCue?.Invoke(CueSlam, t.transform.position, 0);
        }

        private BtStatus SlamTick(float dt) => _leap.IsRunning ? BtStatus.Running : BtStatus.Success;

        private void OnSlamLanded(Vector3 at)
        {
            BossLeap.DamagePlayersAround(at, _leap.Radius, Damage(_slamDamage, 10f));
            if (_shockwavePrefab != null)
                PoolService.Spawn(_shockwavePrefab, at + Vector3.up * 0.05f, Quaternion.identity).Activate(Damage(_shockwaveDamage, 6f));
        }

        private float _globTimer;
        private bool _globFired;

        private void GlobEnter()
        {
            Stop();
            _globTimer = 0f;
            _globFired = false;
        }

        private BtStatus GlobTick(float dt)
        {
            _globTimer += dt;
            const float windup = 0.6f, recover = 0.5f;
            if (!_globFired)
            {
                _visual?.SetTelegraph(Mathf.Clamp01(_globTimer / windup));
                if (_globTimer < windup) return BtStatus.Running;
                _visual?.SetTelegraph(0f);
                FireGlobs();
                _globFired = true;
            }
            return _globTimer >= windup + recover ? BtStatus.Success : BtStatus.Running;
        }

        private void FireGlobs()
        {
            int seed = Random.Range(1, int.MaxValue);
            FireGlobs(seed);
            SkillCue?.Invoke(CueGlobs, transform.position, seed);
        }

        private void FireGlobs(int seed)
        {
            if (_globPrefab == null) return;
            DamageInfo d = Damage(_globDamage, 3f);
            float offset = new SeededRandom(seed).Range(0f, 360f / _globCount);
            for (int i = 0; i < _globCount; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, offset + i * 360f / _globCount, 0f) * Vector3.forward;
                Vector3 origin = transform.position + Vector3.up * 1.2f + dir * 1.2f;
                Attacks.EnemyProjectile p = PoolService.Spawn(_globPrefab, origin, Quaternion.LookRotation(dir));
                p.Launch(dir, _globSpeed, _globRange, transform.position.y, d);
            }
        }

        // ---------- Đổi phase ----------
        private float _transitionTimer;

        private void TransitionEnter()
        {
            Stop();
            _leap.Cancel();
            _transitionTimer = 0f;
            _invulnerable?.Grant(_transitionInvulnerable);
            _visual?.SetTelegraph(1f);
            CameraShake.Shake(0.8f);
        }

        private BtStatus TransitionTick(float dt)
        {
            _transitionTimer += dt;
            if (_transitionTimer < _transitionInvulnerable) return BtStatus.Running;
            _visual?.SetTelegraph(0f);
            Split();
            Phase = 2;
            _nextMergeAt = Time.time + _mergeInterval;
            return BtStatus.Success;
        }

        private void Split()
        {
            SetBodyVisible(false);
            Merged = false;
            if (_fragments.Count == 0)
            {
                for (int i = 0; i < _fragmentCount; i++)
                {
                    SlimeKingFragment f = Instantiate(_fragmentPrefab, transform.parent);
                    f.gameObject.SetActive(false);
                    _fragments.Add(f);
                }
            }
            for (int i = 0; i < _fragments.Count; i++)
            {
                SlimeKingFragment f = _fragments[i];
                Vector3 dir = Quaternion.Euler(0f, i * 360f / _fragments.Count, 0f) * Vector3.forward;
                Vector3 pos = transform.position + dir * 2.2f;
                if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = hit.position;
                f.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                f.gameObject.SetActive(true);
                f.Init(this, _health, _telegraphPrefab);
                f.GetComponentInChildren<EnemyVisual>()?.PlaySpawn(0.35f);
            }
        }

        // ---------- Phase 2 ----------
        private BtStatus FragmentsTick(float dt) => BtStatus.Running; // slime con tự chạy trong Update của chúng

        private BtStatus MergeTick(float dt)
        {
            if (Merged)
            {
                if (Time.time < _mergedUntil) return BtStatus.Running;
                // Hết 3 s: tách ra lại.
                Merged = false;
                SetBodyVisible(false);
                for (int i = 0; i < _fragments.Count; i++)
                {
                    SlimeKingFragment f = _fragments[i];
                    Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f) + i * 360f / _fragments.Count, 0f) * Vector3.forward;
                    Vector3 pos = transform.position + dir * 2.5f;
                    if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = hit.position;
                    f.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                    f.gameObject.SetActive(true);
                    f.GetComponent<NavMeshAgent>().Warp(pos);
                    f.Release();
                    f.GetComponentInChildren<EnemyVisual>()?.PlaySpawn(0.3f);
                }
                _nextMergeAt = Time.time + _mergeInterval;
                return BtStatus.Success;
            }

            if (!_gathering)
            {
                _gathering = true;
                Vector3 center = _home;
                foreach (SlimeKingFragment f in _fragments) f.LeapTo(center);
                return BtStatus.Running;
            }

            bool allArrived = true;
            foreach (SlimeKingFragment f in _fragments) if (f.IsBusy) allArrived = false;
            if (!allArrived) return BtStatus.Running;

            // Nhập thành 1 khối ở giữa phòng: hiện thân boss, ẩn 3 slime, bị thương được trong 3 s.
            _gathering = false;
            Merged = true;
            _mergedUntil = Time.time + _mergedDuration;
            if (_agent.isOnNavMesh) _agent.Warp(_home);
            else transform.position = _home;
            foreach (SlimeKingFragment f in _fragments) f.gameObject.SetActive(false);
            SetBodyVisible(true);
            _visual?.PlaySpawn(0.25f);
            CameraShake.Shake(0.5f);
            return BtStatus.Running;
        }

        private void FollowFragments()
        {
            // Thân boss (ẩn) đi theo trọng tâm 3 slime để mục tiêu/khoảng cách/thanh máu hợp lý.
            int n = 0;
            Vector3 sum = Vector3.zero;
            foreach (SlimeKingFragment f in _fragments) if (f.gameObject.activeSelf) { sum += f.transform.position; n++; }
            if (n == 0) return;
            Vector3 c = sum / n;
            if (_agent.enabled && _agent.isOnNavMesh) _agent.Warp(c);
        }

        private void SetBodyVisible(bool on)
        {
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(on);
            if (_hurtboxCollider != null) _hurtboxCollider.enabled = on;
        }

        // ---------- Con rối (co-op) ----------

        public void SetPuppet(bool on)
        {
            if (IsPuppet == on) return;
            IsPuppet = on;
            if (on)
            {
                _leap.Cancel();
                Stop();
                if (_agent.enabled) _agent.enabled = false;
                foreach (SlimeKingFragment f in _fragments) f.SetPuppet(true);
                return;
            }
            // Master mới tiếp quản giữa trận: AI chạy tiếp từ trạng thái hiện tại.
            if (_active && !_health.IsDead)
            {
                _agent.enabled = true;
                if (_agent.isOnNavMesh) _agent.Warp(transform.position);
            }
            foreach (SlimeKingFragment f in _fragments) f.SetPuppet(false);
        }

        /// <summary>Diễn lại kỹ năng Master vừa ra. Sát thương của bản diễn bị NetGate chặn.</summary>
        public void PuppetCue(byte id, Vector3 point, int seed)
        {
            if (!IsPuppet || !_active || _health.IsDead) return;
            switch (id)
            {
                case CueSlam:
                    _leap.Cancel();
                    _leap.Start(point, () => point);
                    break;
                case CueGlobs:
                    FireGlobs(seed);
                    break;
            }
        }

        /// <summary>Con rối theo phase / nhập-tách của Master.</summary>
        public void PuppetPhase(int phase, bool merged)
        {
            if (!IsPuppet || _health.IsDead) return;
            if (phase == 2 && Phase == 1)
            {
                _leap.Cancel();
                CameraShake.Shake(0.8f);
                Split();
                Phase = 2;
                foreach (SlimeKingFragment f in _fragments) f.SetPuppet(true);
            }
            if (Phase != 2 || merged == Merged) return;
            Merged = merged;
            SetBodyVisible(merged);
            foreach (SlimeKingFragment f in _fragments)
            {
                f.gameObject.SetActive(!merged);
                if (!merged) f.GetComponentInChildren<EnemyVisual>()?.PlaySpawn(0.3f);
            }
            if (merged) { _visual?.PlaySpawn(0.25f); CameraShake.Shake(0.5f); }
        }

        // ---------- Miễn sát thương lúc tách ----------
        /// <summary>Phase 2 khi chưa nhập lại: chặn 100% (Health báo Parried → hiện chữ "Miễn").</summary>
        public float GetReduction(in DamageInfo info) => Phase == 2 && !Merged ? 1f : 0f;

        private void OnImmuneHit(Health h, DamageInfo info)
        {
            EventBus.Publish(new FloatingText("Miễn", info.HitPoint != Vector3.zero ? info.HitPoint : transform.position, new Color(0.75f, 0.75f, 0.8f)));
        }

        // ---------- Khác ----------
        public bool ApplyStun(float duration)
        {
            // Boss chỉ bị choáng ngắn (tối đa 0,5 s) và không bị choáng khi đang chuyển phase.
            if (_health.IsDead || Phase == 2) return false;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + Mathf.Min(duration, 0.5f));
            return true;
        }

        private void OnDied(Health _)
        {
            _leap.Cancel();
            Stop();
            foreach (SlimeKingFragment f in _fragments)
            {
                if (!f.gameObject.activeSelf) continue;
                f.GetComponentInChildren<EnemyVisual>()?.PlayDeath(0.7f);
                Destroy(f.gameObject, 0.75f);
            }
            _fragments.Clear();
            SetBodyVisible(true);
            _visual?.PlayDeath(1.2f);
            CameraShake.Shake(1f);
            _tree.Unregister();
        }

        private void Stop()
        {
            if (!_agent.enabled || !_agent.isOnNavMesh) return;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        private float Distance(Health h)
        {
            Vector3 d = h.transform.position - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private DamageInfo Damage(float amount, float knockback) => new()
        {
            Source = gameObject,
            SourceTeam = Team.Enemy,
            BaseDamage = amount,
            CritMultiplier = 1f,
            Knockback = knockback,
        };
    }

}
