using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies.FSM;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>Nhóm quản lý quái (WaveSpawner của phòng). Quái tách đôi đăng ký con vào cùng nhóm.</summary>
    public interface IEnemyGroup
    {
        void Register(EnemyBrain enemy);
    }

    /// <summary>
    /// "Não" của quái thường (TDD mục 5): nhận <see cref="EnemyDefinition"/>, dựng FSM 8 trạng thái,
    /// và chỉ "suy nghĩ" 10 lần/giây (chia lượt theo instance để các quái không nghĩ cùng một khung hình).
    /// Di chuyển giữa các lần nghĩ vẫn mượt vì NavMeshAgent tự chạy mỗi khung hình.
    /// Co-op (T17): chỉ Master Client chạy component này; máy khác chỉ nhận vị trí + trạng thái.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class EnemyBrain : MonoBehaviour, IEnemyConditions, IPoolable, IStunnable
    {
        [SerializeField] private EnemyDefinition _definition;
        [SerializeField, Min(0.02f)] private float _thinkInterval = 0.1f;
        [SerializeField, Min(0f)] private float _spawnDuration = 0.8f;
        [SerializeField, Min(0f)] private float _patrolRadius = 3f;
        [SerializeField, Range(0.1f, 1f)] private float _patrolSpeedFactor = 0.45f;
        [SerializeField, Min(0f)] private float _despawnDelay = 0.7f;
        [SerializeField, Min(0f)] private float _stunImmunity = 2f;
        [SerializeField] private float _turnSpeed = 540f;
        [Header("Hiệu ứng (lấy từ pool)")]
        [SerializeField] private GameObject _spawnVfx;
        [SerializeField] private GameObject _deathVfx;

        private NavMeshAgent _agent;
        private Collider[] _hurtboxColliders;
        private StateMachine _fsm;
        private EnemyStateSet _states;
        private CooldownState _cooldown;
        private float _nextThink, _lastThink;
        private float _spawnEndTime;
        private float _stunUntil = float.NegativeInfinity, _stunImmuneUntil = float.NegativeInfinity;
        private float _despawnAt = -1f;
        private bool _started;

        public EnemyDefinition Definition => _definition;
        public Health Health { get; private set; }
        public Perception Perception { get; private set; }
        public EnemyAttack Attack { get; private set; }
        public EnemyVisual Visual { get; private set; }
        public StatusEffectHandler Status { get; private set; }
        public NavMeshAgent Agent => _agent;
        public IEnemyGroup Group { get; set; }
        public Vector3 Home { get; set; }
        public float PatrolRadius => _patrolRadius;
        public float PatrolSpeedFactor => _patrolSpeedFactor;
        /// <summary>Chiều đi vòng (+1/-1), cố định theo instance để các quái tản ra hai phía.</summary>
        public int OrbitSign { get; private set; } = 1;
        public bool FaceTarget { get; set; }
        /// <summary>Hệ số tốc chạy / tốc đánh (tinh anh Nhanh Nhẹn ×1,4). Đặt lại 1 khi trả về pool.</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        public float AttackSpeedMultiplier { get; set; } = 1f;
        public bool FaceTargetWhileMoving { get; set; }

        /// <summary>
        /// Co-op (T17): quái ở máy không phải Master là "con rối" – không chạy AI, NavMeshAgent tắt, vị trí/máu/đòn đánh
        /// do ảnh chụp phòng của Master điều khiển. Đòn đánh vẫn chạy để hiện báo trước, nhưng NetGate chặn sát thương.
        /// </summary>
        public bool IsPuppet { get; private set; }

        public Health Target => Perception != null ? Perception.Target : null;
        public string StateName => _fsm?.Current is EnemyState s ? s.Name : "-";
        public IState CurrentState => _fsm?.Current;
        public bool IsSpawning => _fsm?.Current == _states?.Spawn;

        public float DistanceToTarget
        {
            get
            {
                if (Target == null) return float.PositiveInfinity;
                Vector3 d = Target.transform.position - transform.position;
                d.y = 0f;
                return d.magnitude;
            }
        }

        // ---------- IEnemyConditions ----------
        public bool IsDead => Health.IsDead;
        public bool IsStunned => Time.time < _stunUntil;
        public bool SpawnFinished => Time.time >= _spawnEndTime;
        public bool HasTarget => Target != null && !Target.IsDead;
        public bool InAttackRange => HasTarget && Perception.TargetVisible && DistanceToTarget <= _definition.AttackRange;
        public bool TooClose => _definition.PreferredRange > 0f && HasTarget && DistanceToTarget < _definition.PreferredRange * 0.6f;
        public bool FarEnough => !HasTarget || DistanceToTarget >= _definition.PreferredRange * 0.9f;
        public bool TryAcquireAttackToken() => !_definition.IsMelee || AttackTokens.TryAcquire(Target, this);
        public bool AttackFinished => Attack == null || !Attack.IsRunning;
        public bool CooldownFinished => Time.time >= _cooldown.EndTime;

        public bool ReachedDestination =>
            !_agent.pathPending && (!_agent.hasPath || _agent.remainingDistance <= _agent.stoppingDistance + 0.05f);

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            Health = GetComponent<Health>();
            Perception = GetComponent<Perception>();
            if (Perception == null) Perception = gameObject.AddComponent<Perception>();
            Attack = GetComponent<EnemyAttack>();
            Visual = GetComponentInChildren<EnemyVisual>();
            Status = GetComponent<StatusEffectHandler>();
            if (Status == null) Status = gameObject.AddComponent<StatusEffectHandler>();

            var hurtboxes = GetComponentsInChildren<Hurtbox>(true);
            _hurtboxColliders = new Collider[hurtboxes.Length];
            for (int i = 0; i < hurtboxes.Length; i++) _hurtboxColliders[i] = hurtboxes[i].GetComponent<Collider>();

            OrbitSign = (GetInstanceID() & 1) == 0 ? 1 : -1;
            ApplyDefinition();

            _states = new EnemyStateSet
            {
                Spawn = new SpawnState(this),
                Patrol = new PatrolState(this),
                Chase = new ChaseState(this),
                Attack = new AttackState(this),
                Cooldown = _cooldown = new CooldownState(this),
                Retreat = new RetreatState(this),
                Stunned = new StunnedState(this),
                Dead = new DeadState(this),
            };
            _fsm = EnemyFsm.Build(_states, this);
            _fsm.StateChanged += OnStateChanged;
        }

        private void ApplyDefinition()
        {
            if (_definition == null)
            {
                Debug.LogError($"[EnemyBrain] '{name}' chưa gán EnemyDefinition.", this);
                return;
            }
            Health.Team = Team.Enemy;
            Health.SetMaxHealth(_definition.MaxHealth, true);
            Health.Armor = _definition.Armor;
            _agent.speed = _definition.MoveSpeed;
            Perception.DetectionRadius = _definition.DetectionRadius;
            if (TryGetComponent(out Knockback kb)) kb.Resistance = _definition.KnockbackResistance;
        }

        private void OnEnable()
        {
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
        }

        private void OnDisable()
        {
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
            AttackTokens.ReleaseAll(this);
        }

        private void Start()
        {
            if (!_started) Restart(_spawnDuration);
        }

        /// <summary>Bắt đầu lại từ trạng thái Xuất hiện (lấy từ pool, quái con tách ra).</summary>
        public void Restart(float spawnDuration)
        {
            _started = true;
            _despawnAt = -1f;
            _stunUntil = _stunImmuneUntil = float.NegativeInfinity;
            _spawnEndTime = Time.time + spawnDuration;
            if (_definition != null) Health.SetMaxHealth(EnemyScaling.ScaleHealth(_definition.MaxHealth), refill: true); // hệ số theo tầng
            FaceTarget = FaceTargetWhileMoving = false;
            Home = transform.position;
            Perception.ResetState();
            Status.Clear();
            if (Attack != null) Attack.Cancel();
            SetHurtboxes(true);

            // Prefab để NavMeshAgent tắt sẵn: tạo sẵn trong pool (ở gốc tọa độ, không có NavMesh) không báo lỗi.
            // Chỉ bật khi đã đặt quái đúng chỗ xuất hiện.
            if (!_agent.enabled) _agent.enabled = true;
            if (_agent.isOnNavMesh) _agent.Warp(transform.position);
            if (Visual != null) Visual.PlaySpawn(spawnDuration);
            if (_spawnVfx != null && spawnDuration > 0.3f) PooledVfx.Play(_spawnVfx, transform.position);

            // Lệch pha suy nghĩ theo instance: 10 quái không cùng tính trong một khung hình.
            _lastThink = Time.time;
            _nextThink = Time.time + _thinkInterval * ((GetInstanceID() & 7) / 8f);
            _fsm.ForceState(_states.Spawn);
        }

        private void Update()
        {
            float now = Time.time;
            if (_despawnAt >= 0f)
            {
                if (now >= _despawnAt) { _despawnAt = -1f; PoolService.Release(gameObject); }
                return;
            }
            if (IsPuppet) return;
            if (now >= _nextThink) Think();
            UpdateFacing(Time.deltaTime);
        }

        private void Think()
        {
            float now = Time.time;
            float dt = now - _lastThink;
            _lastThink = now;
            _nextThink = now + _thinkInterval;
            if (!Health.IsDead) Perception.Tick(now, dt);
            _fsm.Tick(dt);
        }

        private void UpdateFacing(float dt)
        {
            bool moving = _agent.enabled && _agent.velocity.sqrMagnitude > 0.04f;
            bool face = FaceTarget || (FaceTargetWhileMoving && moving);
            _agent.updateRotation = !face;
            if (!face || Target == null || dt <= 0f) return;
            Vector3 d = Target.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), _turnSpeed * dt);
        }

        // ---------- Điều khiển di chuyển (các trạng thái gọi) ----------
        public void MoveTo(Vector3 destination, float speedFactor, float stoppingDistance)
        {
            if (!_agent.isOnNavMesh) return;
            _agent.isStopped = false;
            _agent.speed = _definition.MoveSpeed * speedFactor * SpeedMultiplier * (Status != null ? Status.SpeedMultiplier : 1f);
            _agent.stoppingDistance = stoppingDistance;
            _agent.SetDestination(destination);
        }

        public void Stop()
        {
            if (!_agent.isOnNavMesh) return;
            _agent.isStopped = true;
            _agent.ResetPath();
            _agent.velocity = Vector3.zero;
        }

        public void FaceTargetImmediately()
        {
            if (Target == null) return;
            Vector3 d = Target.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }

        /// <summary>Gây choáng (không cộng dồn; hết choáng được miễn choáng 2 s). Trả về false nếu đang miễn.</summary>
        public bool ApplyStun(float duration)
        {
            if (Health.IsDead || duration <= 0f) return false;
            float now = Time.time;
            if (now < _stunUntil || now < _stunImmuneUntil) return false;
            _stunUntil = now + duration;
            _stunImmuneUntil = _stunUntil + _stunImmunity;
            Think(); // phản ứng ngay, không chờ lượt nghĩ kế tiếp
            return true;
        }

        private void OnDamaged(Health health, in DamageInfo info, in DamageResult result)
        {
            if (info.Source != null && info.Source.TryGetComponent(out Health attacker))
                Perception.ReportDamage(attacker, result.Amount, Health.Max);
        }

        private void OnDied(Health _)
        {
            if (IsPuppet) { OnEnterDead(); return; } // con rối: Master đã quyết định chết, chỉ diễn hoạt cảnh
            Think(); // vào trạng thái Chết ngay trong khung hình bị hạ
        }

        // ---------- Co-op: con rối ----------

        /// <summary>Bật/tắt chế độ con rối. Tắt (Master mới tiếp quản) thì AI chạy tiếp từ vị trí hiện tại.</summary>
        public void SetPuppet(bool on)
        {
            if (IsPuppet == on) return;
            IsPuppet = on;
            if (on)
            {
                if (Attack != null) Attack.Cancel();
                AttackTokens.ReleaseAll(this);
                FaceTarget = FaceTargetWhileMoving = false;
                if (_agent.enabled) _agent.enabled = false;
                return;
            }
            if (Health.IsDead) return;
            if (!_agent.enabled) _agent.enabled = true;
            if (_agent.isOnNavMesh) _agent.Warp(transform.position);
            _spawnEndTime = Time.time;
            _lastThink = Time.time;
            _nextThink = Time.time;
            _fsm.ForceState(_states.Spawn); // hết thời gian xuất hiện ngay → lượt nghĩ sau chọn trạng thái phù hợp
        }

        /// <summary>Con rối diễn đòn đánh Master vừa ra (báo trước, hoạt ảnh); sát thương bị NetGate chặn.</summary>
        public void PuppetAttack(Health target)
        {
            if (!IsPuppet || Attack == null || Health.IsDead) return;
            Attack.Cancel();
            Attack.Begin(this, target);
        }

        public void PuppetStunned(bool stunned)
        {
            if (Visual != null) Visual.SetStunned(stunned);
        }

        private void OnStateChanged(IState from, IState to)
        {
            // Chỉ giữ vé tấn công trong lúc Tấn công / Hồi chiêu.
            if (to != _states.Attack && to != _states.Cooldown) AttackTokens.ReleaseAll(this);
        }

        internal void OnEnterDead()
        {
            Stop();
            SetHurtboxes(false);
            if (Attack != null) Attack.Cancel();
            AttackTokens.ReleaseAll(this);
            if (Visual != null) Visual.PlayDeath(_despawnDelay);
            if (_deathVfx != null) PooledVfx.Play(_deathVfx, transform.position + Vector3.up * 0.4f);
            _despawnAt = Time.time + _despawnDelay;
        }

        private void SetHurtboxes(bool on)
        {
            for (int i = 0; i < _hurtboxColliders.Length; i++)
                if (_hurtboxColliders[i] != null) _hurtboxColliders[i].enabled = on;
        }

        void IPoolable.OnSpawned() => Restart(_spawnDuration);

        void IPoolable.OnDespawned()
        {
            IsPuppet = false;
            if (Attack != null) Attack.Cancel();
            AttackTokens.ReleaseAll(this);
            Group = null;
            _despawnAt = -1f;
            if (TryGetComponent(out Knockback kb)) kb.Clear();
        }
    }
}
