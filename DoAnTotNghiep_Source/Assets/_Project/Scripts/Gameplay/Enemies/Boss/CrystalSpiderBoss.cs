using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.AI.BT;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Hazards;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Boss 2 – Nhện Pha Lê (GDD mục 5, TDD mục 5 "Cây của Nhện Pha Lê"), 1.600 máu, 3 phase (đổi ở 60% và 25%,
    /// mỗi lần gầm + bất tử 0,5 s):
    /// - Phase 1: cắn (gần &lt; 4 m, hình nón); phun tơ làm chậm; mọc pha lê nổ quanh phòng (vật cản NavMeshObstacle Carve);
    ///   lao tới mục tiêu (dải đỏ báo hướng; lao qua pha lê thì kích nổ – người chơi dụ boss vào pha lê được).
    /// - Phase 2: leo lên trần (không bị đánh), thả 7 pha lê rơi có vòng đỏ báo trước, rồi đáp xuống chỗ người chơi;
    ///   phun 3 luồng tơ; vẫn cắn và mọc pha lê.
    /// - Phase 3: 4 tia sáng pha lê quét xoay quanh boss (khe giữa các tia để né); lao tới thường xuyên hơn.
    /// Mỗi đòn đặt cờ "đang bận" để các nhánh hồi chiêu khác không chen ngang (chỉ chết / choáng / đổi phase được chen).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class CrystalSpiderBoss : MonoBehaviour, IBossController, IStunnable, IPuppetBoss
    {
        public const string BossName = "Nhện Pha Lê";
        public const string BossId = "boss.crystal_spider";

        [Header("Tham chiếu")]
        [SerializeField] private Transform _visualRoot;
        [SerializeField] private Collider _hurtboxCollider;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private GameObject _conePrefab;
        [SerializeField] private Attacks.EnemyProjectile _webPrefab;
        [SerializeField] private ExplodingCrystal _crystalPrefab;
        [SerializeField] private FallingCrystal _fallingPrefab;
        [SerializeField] private SweepBeam _beamPrefab;

        [Header("Chung")]
        [SerializeField] private float _moveSpeed = 3.4f;
        [SerializeField, Range(0.05f, 0.95f)] private float _phase2Threshold = 0.6f;
        [SerializeField, Range(0.05f, 0.95f)] private float _phase3Threshold = 0.25f;
        [SerializeField] private float _transitionInvulnerable = 0.5f;

        [Header("Cắn")]
        [SerializeField] private float _biteRange = 4f;
        [SerializeField] private float _biteRadius = 3.6f;
        [SerializeField] private float _biteAngle = 110f;
        [SerializeField] private float _biteDamage = 20f;
        [SerializeField] private float _biteWindup = 0.45f;
        [SerializeField] private float _biteCooldown = 1f;

        [Header("Phun tơ")]
        [SerializeField] private float _webCooldown = 6f;
        [SerializeField] private float _webCooldownP2 = 5f;
        [SerializeField] private float _webDamage = 10f;
        [SerializeField] private float _webSpeed = 10f;
        [SerializeField] private float _webRange = 14f;

        [Header("Mọc pha lê")]
        [SerializeField] private float _crystalCooldown = 9f;
        [SerializeField] private int _crystalCount = 3;
        [SerializeField] private int _maxCrystals = 6;
        [SerializeField] private float _arenaRadius = 9f;

        [Header("Lao tới")]
        [SerializeField] private float _lungeCooldown = 4f;
        [SerializeField] private float _lungeCooldownP3 = 2.5f;
        [SerializeField] private float _lungeDistance = 9f;
        [SerializeField] private float _lungeSpeed = 16f;
        [SerializeField] private float _lungeDamage = 22f;
        [SerializeField] private float _lungeWindup = 0.6f;

        [Header("Phase 2: leo trần")]
        [SerializeField] private float _ceilingCooldown = 10f;
        [SerializeField] private int _ceilingDrops = 7;
        [SerializeField] private float _dropInterval = 0.45f;
        [SerializeField] private float _dropDamage = 16f;
        [SerializeField] private float _dropRadius = 1.5f;
        [SerializeField] private float _ceilingHeight = 7f;
        [SerializeField] private float _landDamage = 22f;
        [SerializeField] private float _landRadius = 2.6f;

        [Header("Phase 3: tia sáng")]
        [SerializeField] private float _beamCooldown = 8f;
        [SerializeField] private int _beamCount = 4;
        [SerializeField] private float _beamSpeed = 32f;
        [SerializeField] private float _beamTelegraph = 1f;
        [SerializeField] private float _beamActive = 5f;
        [SerializeField] private float _beamDamage = 12f;

        private NavMeshAgent _agent;
        private Health _health;
        private Invulnerability _invulnerable;
        private Perception _perception;
        private EnemyVisual _visual;
        private BehaviorTree _tree;
        private Vector3 _home;
        private bool _active, _busy, _hidden;
        private float _stunUntil;
        private readonly List<ExplodingCrystal> _crystals = new();
        private readonly List<FallingCrystal> _drops = new();
        private readonly List<SweepBeam> _beams = new();

        public string DisplayName => BossName;
        public string Id => BossId;
        public float[] PhaseThresholds => new[] { _phase2Threshold, _phase3Threshold };
        public int Phase { get; private set; } = 1;
        public bool IsActive => _active;
        /// <summary>Đang ở trên trần (phase 2): không bị đánh, không hiện thân.</summary>
        public bool IsOnCeiling => _hidden;
        public BehaviorTree Tree => _tree;
        public Health Health => _health;
        public Health Target => IsPuppet ? _puppetTarget : (_perception != null ? _perception.Target : null);
        /// <summary>Tên hành động đang chạy (test, debug).</summary>
        public string CurrentAction { get; private set; } = "-";
        public IReadOnlyList<ExplodingCrystal> Crystals => _crystals;
        public IReadOnlyList<SweepBeam> Beams => _beams;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<Health>();
            _invulnerable = GetComponent<Invulnerability>();
            _perception = GetComponent<Perception>();
            _visual = GetComponentInChildren<EnemyVisual>();
            _agent.speed = _moveSpeed;
            if (_webPrefab != null) PoolService.Prewarm(_webPrefab.gameObject, 3);
            if (_crystalPrefab != null) PoolService.Prewarm(_crystalPrefab.gameObject, _maxCrystals);
            if (_fallingPrefab != null) PoolService.Prewarm(_fallingPrefab.gameObject, _ceilingDrops);
            if (_beamPrefab != null) PoolService.Prewarm(_beamPrefab.gameObject, _beamCount);
            if (_conePrefab != null) PoolService.Prewarm(_conePrefab, 1);
            _tree = BuildTree();
        }

        private void OnEnable() => _health.Died += OnDied;

        private void OnDisable()
        {
            _health.Died -= OnDied;
            _tree?.Unregister();
        }

        public void Activate()
        {
            _home = transform.position;
            _active = true;
            _agent.enabled = true;
            if (IsPuppet) { _agent.updatePosition = false; _agent.updateRotation = false; }
            _visual?.PlaySpawn(0.8f);
            _tree.Register();
        }

        // ===================== Behavior Tree =====================

        private BehaviorTree BuildTree()
        {
            // Mỗi phase một bản nút riêng (cùng hàm) để BT Debugger tô đúng nút đang chạy.
            // Cắn đứng SAU các chiêu có hồi chiêu và có hồi 1 s: nếu để cắn trước (như sơ đồ rút gọn trong TDD),
            // người chơi đứng sát thì boss cắn liên tục và không bao giờ dùng chiêu khác.
            BtNode Bite() => Try("Cắn", () => Target != null && Distance(Target) < _biteRange,
                new Cooldown("Hồi 1 s", _biteCooldown, Act("Cắn (nón 110°)", BiteTick, BiteEnter, BiteAbort)));
            BtNode Chase() => new ActionNode("Đuổi theo", ChaseTick);

            var root = new Selector("Gốc",
                new Sequence("Đã chết",
                    new Condition("Hết máu?", () => _health.IsDead),
                    new ActionNode("Nằm im", _ => BtStatus.Running)),
                new Sequence("Bị choáng",
                    new Condition("Đang choáng?", () => Time.time < _stunUntil),
                    new ActionNode("Đứng yên", _ => { Stop(); return BtStatus.Running; })),
                new Sequence("Đổi phase",
                    new Condition("Máu vượt ngưỡng phase kế?", NeedsTransition),
                    new ActionNode("Gầm + bất tử 0,5 s, phase += 1", TransitionTick, TransitionEnter)),
                new Sequence("Phase 3",
                    new Condition("Phase == 3?", () => Phase == 3),
                    new Selector("Phase 3: chọn",
                        Try("Tia sáng", () => true, new Cooldown("Hồi 8 s", _beamCooldown,
                            Act("Tia sáng phản chiếu quét phòng", BeamTick, BeamEnter, BeamAbort), initialDelay: 0f)),
                        Try("Lao tới", LungeAllowed, new Cooldown("Hồi 2,5 s", _lungeCooldownP3,
                            Act("Lao tới mục tiêu", LungeTick, LungeEnter, LungeAbort))),
                        Bite(),
                        Chase())),
                new Sequence("Phase 2",
                    new Condition("Phase == 2?", () => Phase == 2),
                    new Selector("Phase 2: chọn",
                        Try("Leo trần", () => true, new Cooldown("Hồi 10 s", _ceilingCooldown,
                            Act("Leo trần, thả pha lê", CeilingTick, CeilingEnter, CeilingAbort), initialDelay: 0f)),
                        Try("Phun tơ ×3", () => Target != null, new Cooldown("Hồi 5 s", _webCooldownP2,
                            Act("Phun 3 luồng tơ", WebTick, WebEnter, WebAbort))),
                        Try("Mọc pha lê", CanGrowCrystals, new Cooldown("Hồi 9 s", _crystalCooldown,
                            Act("Mọc pha lê quanh phòng", CrystalTick, CrystalEnter, CrystalAbort))),
                        Bite(),
                        Chase())),
                new Selector("Phase 1",
                    Try("Mọc pha lê", CanGrowCrystals, new Cooldown("Hồi 9 s", _crystalCooldown,
                        Act("Mọc pha lê quanh phòng", CrystalTick, CrystalEnter, CrystalAbort), initialDelay: 3f)),
                    Try("Phun tơ", () => Target != null, new Cooldown("Hồi 6 s", _webCooldown,
                        Act("Phun tơ làm chậm", WebTick, WebEnter, WebAbort), initialDelay: 1.5f)),
                    Try("Lao tới", LungeAllowed, new Cooldown("Hồi 4 s", _lungeCooldown,
                        Act("Lao tới mục tiêu", LungeTick, LungeEnter, LungeAbort), initialDelay: 2.5f)),
                    Bite(),
                    Chase()));
            return new BehaviorTree(BossName, root);
        }

        /// <summary>Nhánh chỉ được chọn khi boss rảnh (không đang ra đòn khác) và điều kiện đúng. Đòn đang chạy vẫn chạy tiếp vì Sequence nhớ vị trí.</summary>
        private BtNode Try(string name, Func<bool> when, BtNode node) =>
            new Sequence(name, new Condition(name + ": rảnh?", () => !_busy && when()), node);

        /// <summary>Hành động đặt cờ "đang bận" từ lúc bắt đầu tới khi xong hoặc bị ngắt.</summary>
        private ActionNode Act(string name, Func<float, BtStatus> tick, Action enter, Action abort)
        {
            BtStatus T(float dt)
            {
                BtStatus s = tick(dt);
                if (s != BtStatus.Running) { _busy = false; CurrentAction = "-"; }
                return s;
            }
            void E() { _busy = true; CurrentAction = name; enter?.Invoke(); }
            void A() { _busy = false; CurrentAction = "-"; abort?.Invoke(); }
            int id = _replay.Register(T, E, A); // con rối diễn lại theo id
            return new ActionNode(name, T, () => { BeginCue(id); E(); }, A);
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (IsPuppet)
            {
                if (!_health.IsDead) _replay.Tick(dt);
                if (_agent.enabled) _agent.nextPosition = transform.position; // vị trí do ảnh chụp đặt
                return;
            }
            if (!_health.IsDead && _perception != null) _perception.Tick(Time.time, dt);
            _tree.Tick(dt); // một boss → cây chạy mỗi khung hình
        }

        private bool NeedsTransition() =>
            (Phase == 1 && _health.Normalized <= _phase2Threshold) || (Phase == 2 && _health.Normalized <= _phase3Threshold);

        private bool LungeAllowed()
        {
            if (Target == null) return false;
            float d = Distance(Target);
            return d >= _biteRange && d <= _lungeDistance + 3f;
        }

        private bool CanGrowCrystals() => _crystalPrefab != null && ActiveCrystals() < _maxCrystals;

        // ---------- Đuổi theo ----------
        private BtStatus ChaseTick(float dt)
        {
            if (Target == null || !_agent.isOnNavMesh) { Stop(); return BtStatus.Running; }
            _agent.isStopped = false;
            _agent.speed = _moveSpeed;
            _agent.stoppingDistance = _biteRange * 0.6f;
            _agent.SetDestination(Target.transform.position);
            return BtStatus.Running;
        }

        // ---------- Cắn ----------
        private float _timer;
        private bool _fired;
        private Vector3 _dir;
        private ConeTelegraph _cone;

        private void BiteEnter()
        {
            Stop();
            _timer = 0f;
            _fired = false;
            _dir = DirTo(Target);
            _cone = ConeTelegraph.Spawn(_conePrefab, transform.position, _dir, _biteRadius, _biteAngle);
        }

        private BtStatus BiteTick(float dt)
        {
            _timer += dt;
            if (!_fired)
            {
                float t = Mathf.Clamp01(_timer / _biteWindup);
                if (t < 0.7f && Target != null) _dir = DirTo(Target);
                Face(_dir);
                _visual?.SetTelegraph(t);
                if (_cone != null) _cone.Show(transform.position, _dir, _biteRadius, _biteAngle, t);
                if (_timer < _biteWindup) return BtStatus.Running;
                _fired = true;
                _visual?.SetTelegraph(0f);
                HideCone();
                DamageCone(transform.position, _dir, _biteRadius, _biteAngle, Damage(_biteDamage, 7f));
            }
            return _timer >= _biteWindup + 0.5f ? BtStatus.Success : BtStatus.Running;
        }

        private void BiteAbort()
        {
            _visual?.SetTelegraph(0f);
            HideCone();
        }

        // ---------- Phun tơ ----------
        private void WebEnter()
        {
            Stop();
            _timer = 0f;
            _fired = false;
        }

        private BtStatus WebTick(float dt)
        {
            _timer += dt;
            const float windup = 0.5f;
            if (!_fired)
            {
                if (Target != null) Face(DirTo(Target));
                _visual?.SetTelegraph(Mathf.Clamp01(_timer / windup));
                if (_timer < windup) return BtStatus.Running;
                _fired = true;
                _visual?.SetTelegraph(0f);
                FireWebs(Phase >= 2 ? 3 : 1);
            }
            return _timer >= windup + 0.4f ? BtStatus.Success : BtStatus.Running;
        }

        private void WebAbort() => _visual?.SetTelegraph(0f);

        private void FireWebs(int count)
        {
            if (_webPrefab == null) return;
            Vector3 baseDir = Target != null ? DirTo(Target) : transform.forward;
            DamageInfo d = Damage(_webDamage, 2f);
            for (int i = 0; i < count; i++)
            {
                float spread = count == 1 ? 0f : Mathf.Lerp(-20f, 20f, i / (float)(count - 1));
                Vector3 dir = Quaternion.Euler(0f, spread, 0f) * baseDir;
                Vector3 origin = transform.position + Vector3.up * 0.9f + dir * 1.4f;
                Attacks.EnemyProjectile p = PoolService.Spawn(_webPrefab, origin, Quaternion.LookRotation(dir));
                p.Launch(dir, _webSpeed, _webRange, transform.position.y, d);
            }
        }

        // ---------- Mọc pha lê ----------
        private void CrystalEnter()
        {
            Stop();
            _timer = 0f;
            _fired = false;
        }

        private BtStatus CrystalTick(float dt)
        {
            _timer += dt;
            const float windup = 0.6f;
            if (!_fired)
            {
                _visual?.SetTelegraph(Mathf.Clamp01(_timer / windup));
                if (_timer < windup) return BtStatus.Running;
                _fired = true;
                _visual?.SetTelegraph(0f);
                CameraShake.Shake(0.3f);
                GrowCrystals(Mathf.Min(_crystalCount, _maxCrystals - ActiveCrystals()));
            }
            return _timer >= windup + 0.3f ? BtStatus.Success : BtStatus.Running;
        }

        private void CrystalAbort() => _visual?.SetTelegraph(0f);

        private int ActiveCrystals()
        {
            _crystals.RemoveAll(c => c == null || !c.isActiveAndEnabled || c.HasExploded);
            return _crystals.Count;
        }

        /// <summary>Mọc pha lê ở các điểm ngẫu nhiên trên NavMesh quanh tâm phòng, cách người chơi / boss / pha lê khác.</summary>
        public int GrowCrystals(int count)
        {
            if (_crystalPrefab == null || count <= 0) return 0;
            int grown = 0;
            for (int attempt = 0; attempt < count * 12 && grown < count; attempt++)
            {
                Vector2 r = InsideUnitCircle() * _arenaRadius;
                Vector3 p = _home + new Vector3(r.x, 0f, r.y);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                p = hit.position;
                if (TooClose(p)) continue;
                ExplodingCrystal c = PoolService.Spawn(_crystalPrefab, p, Quaternion.Euler(0f, _rng.Range(0f, 360f), 0f));
                _crystals.Add(c);
                grown++;
            }
            return grown;
        }

        private bool TooClose(Vector3 p)
        {
            if (Flat(p - transform.position) < 3f) return true;
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
                if (players[i] != null && Flat(p - players[i].transform.position) < 2.5f) return true;
            foreach (ExplodingCrystal c in ExplodingCrystal.Active)
                if (c != null && !c.HasExploded && Flat(p - c.transform.position) < 2.2f) return true;
            return false;
        }

        // ---------- Lao tới ----------
        private bool _charging;
        private float _travelled;
        private GroundTelegraph _lane;
        private readonly HashSet<Health> _lungeHit = new();

        private void LungeEnter()
        {
            Stop();
            _timer = 0f;
            _charging = false;
            _travelled = 0f;
            _lungeHit.Clear();
            _dir = DirTo(Target);
            _lane = GroundTelegraph.Spawn(_telegraphPrefab, transform.position, 1f);
        }

        private BtStatus LungeTick(float dt)
        {
            _timer += dt;
            if (!_charging)
            {
                float t = Mathf.Clamp01(_timer / _lungeWindup);
                if (t < 0.7f && Target != null) _dir = DirTo(Target);
                Face(_dir);
                _visual?.SetTelegraph(t);
                ShowLane(t);
                if (_timer < _lungeWindup) return BtStatus.Running;
                _charging = true;
                _timer = 0f;
                _visual?.SetTelegraph(0f);
                HideLane();
            }
            if (_travelled < _lungeDistance)
            {
                float step = _lungeSpeed * dt;
                Vector3 before = transform.position;
                if (_agent.isOnNavMesh) _agent.Move(_dir * step);
                float moved = Flat(transform.position - before);
                _travelled += moved;
                LungeContacts();
                if (moved < step * 0.3f) { _travelled = _lungeDistance; CameraShake.Shake(0.4f); } // đâm tường / pha lê
                return BtStatus.Running;
            }
            return _timer >= _lungeDistance / _lungeSpeed + 0.5f ? BtStatus.Success : BtStatus.Running;
        }

        /// <summary>Lúc lao: húc người chơi (mỗi người một lần) và kích nổ pha lê trên đường.</summary>
        private void LungeContacts()
        {
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead || _lungeHit.Contains(p) || Flat(p.transform.position - transform.position) > 1.7f) continue;
                _lungeHit.Add(p);
                Hurtbox hb = p.GetComponentInChildren<Hurtbox>();
                if (hb == null) continue;
                DamageInfo info = Damage(_lungeDamage, 12f);
                info.Direction = _dir;
                info.HitPoint = p.transform.position + Vector3.up;
                hb.ReceiveHit(info);
            }
            foreach (ExplodingCrystal c in ExplodingCrystal.Active.ToArrayCopy())
                if (c != null && !c.HasExploded && !c.IsArmed && Flat(c.transform.position - transform.position) < 2f) c.Arm(0.15f);
        }

        private void LungeAbort()
        {
            _visual?.SetTelegraph(0f);
            HideLane();
        }

        private void ShowLane(float fill)
        {
            if (_lane == null) return;
            _lane.Show(transform.position + _dir * (_lungeDistance * 0.5f), 1f, fill);
            _lane.transform.rotation = Quaternion.LookRotation(_dir);
            _lane.transform.localScale = new Vector3(1.6f * 0.5f, 1f, _lungeDistance * 0.5f);
        }

        private void HideLane()
        {
            if (_lane == null) return;
            _lane.transform.localScale = Vector3.one;
            _lane.transform.rotation = Quaternion.identity;
            _lane.Hide();
            _lane = null;
        }

        // ---------- Phase 2: leo trần ----------
        private enum CeilingStep { Rise, Drop, Land, Descend, Recover }
        private CeilingStep _ceiling;
        private int _dropsLeft;
        private float _nextDropAt;
        private Vector3 _landAt;
        private GroundTelegraph _landTelegraph;

        private void CeilingEnter()
        {
            Stop();
            _timer = 0f;
            _ceiling = CeilingStep.Rise;
            _dropsLeft = _ceilingDrops;
        }

        private BtStatus CeilingTick(float dt)
        {
            _timer += dt;
            switch (_ceiling)
            {
                case CeilingStep.Rise:
                {
                    const float rise = 0.6f;
                    float t = Mathf.Clamp01(_timer / rise);
                    _visual?.SetAir(_ceilingHeight * t * t, t);
                    if (_timer < rise) return BtStatus.Running;
                    SetHidden(true);
                    _ceiling = CeilingStep.Drop;
                    _timer = 0f;
                    _nextDropAt = 0.2f;
                    return BtStatus.Running;
                }
                case CeilingStep.Drop:
                    if (_dropsLeft > 0 && _timer >= _nextDropAt)
                    {
                        DropCrystal(_ceilingDrops - _dropsLeft);
                        _dropsLeft--;
                        _nextDropAt = _timer + _dropInterval;
                    }
                    if (_dropsLeft > 0 || _timer < _nextDropAt + 0.6f) return BtStatus.Running;
                    _landAt = LandPoint();
                    if (_agent.isOnNavMesh) _agent.Warp(_landAt); else transform.position = _landAt;
                    _landTelegraph = GroundTelegraph.Spawn(_telegraphPrefab, _landAt, _landRadius);
                    _ceiling = CeilingStep.Land;
                    _timer = 0f;
                    return BtStatus.Running;
                case CeilingStep.Land:
                {
                    const float warn = 1f;
                    if (_landTelegraph != null) _landTelegraph.Show(_landAt, _landRadius, Mathf.Clamp01(_timer / warn));
                    if (_timer < warn) return BtStatus.Running;
                    SetHidden(false);
                    _ceiling = CeilingStep.Descend;
                    _timer = 0f;
                    return BtStatus.Running;
                }
                case CeilingStep.Descend:
                {
                    const float fall = 0.3f;
                    float f = Mathf.Clamp01(_timer / fall);
                    _visual?.SetAir(_ceilingHeight * (1f - f * f), 1f - f);
                    if (_timer < fall) return BtStatus.Running;
                    _visual?.SetAir(0f, 0f);
                    if (_landTelegraph != null) _landTelegraph.Hide();
                    _landTelegraph = null;
                    CameraShake.Shake(0.8f);
                    BossLeap.DamagePlayersAround(transform.position, _landRadius, Damage(_landDamage, 10f));
                    _ceiling = CeilingStep.Recover;
                    _timer = 0f;
                    return BtStatus.Running;
                }
                default:
                    return _timer >= 0.6f ? BtStatus.Success : BtStatus.Running;
            }
        }

        private void DropCrystal(int index)
        {
            if (_fallingPrefab == null) return;
            Vector3 p;
            // Rơi xen kẽ: vào chỗ người chơi đang đứng và điểm ngẫu nhiên quanh phòng.
            Health target = Target;
            if (index % 2 == 0 && target != null && !target.IsDead) p = target.transform.position;
            else
            {
                Vector2 r = InsideUnitCircle() * _arenaRadius;
                p = _home + new Vector3(r.x, 0f, r.y);
            }
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) p = hit.position;
            FallingCrystal f = PoolService.Spawn(_fallingPrefab, p, Quaternion.Euler(0f, _rng.Range(0f, 360f), 0f));
            f.Launch(p, 1f, _dropRadius, Damage(_dropDamage, 4f));
            _drops.Add(f);
        }

        private Vector3 LandPoint()
        {
            Vector3 p = Target != null ? Target.transform.position : _home;
            return NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : _home;
        }

        private void CeilingAbort()
        {
            SetHidden(false);
            _visual?.SetAir(0f, 0f);
            if (_landTelegraph != null) _landTelegraph.Hide();
            _landTelegraph = null;
        }

        private void SetHidden(bool hidden)
        {
            _hidden = hidden;
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(!hidden);
            if (_hurtboxCollider != null) _hurtboxCollider.enabled = !hidden;
        }

        // ---------- Phase 3: tia sáng ----------
        private void BeamEnter()
        {
            Stop();
            _timer = 0f;
            _beams.Clear();
            if (_beamPrefab == null) return;
            float start = _rng.Range(0f, 360f);
            float speed = _beamSpeed * (_rng.Value < 0.5f ? -1f : 1f);
            DamageInfo d = Damage(_beamDamage, 3f);
            for (int i = 0; i < _beamCount; i++)
            {
                SweepBeam b = PoolService.Spawn(_beamPrefab, transform.position, Quaternion.identity);
                b.Begin(transform, start + i * 360f / _beamCount, speed, _beamTelegraph, _beamActive, d);
                _beams.Add(b);
            }
            CameraShake.Shake(0.4f);
        }

        private BtStatus BeamTick(float dt)
        {
            _timer += dt;
            _visual?.SetTelegraph(_timer < _beamTelegraph ? _timer / _beamTelegraph : 0.35f + 0.1f * Mathf.Sin(_timer * 8f));
            if (_timer < _beamTelegraph + _beamActive + 0.3f) return BtStatus.Running;
            _visual?.SetTelegraph(0f);
            _beams.Clear();
            return BtStatus.Success;
        }

        private void BeamAbort()
        {
            _visual?.SetTelegraph(0f);
            foreach (SweepBeam b in _beams) if (b != null && b.IsRunning) b.Stop();
            _beams.Clear();
        }

        // ---------- Đổi phase ----------
        private void TransitionEnter()
        {
            Stop();
            _timer = 0f;
            _invulnerable?.Grant(_transitionInvulnerable);
            _visual?.SetTelegraph(1f);
            CameraShake.Shake(0.8f);
        }

        private BtStatus TransitionTick(float dt)
        {
            _timer += dt;
            if (_timer < _transitionInvulnerable) return BtStatus.Running;
            _visual?.SetTelegraph(0f);
            CompleteTransition();
            return BtStatus.Success;
        }

        private void CompleteTransition()
        {
            Phase++;
            EventBus.Publish(new FloatingText(Phase == 2 ? "Leo trần!" : "Pha lê phản chiếu!", transform.position + Vector3.up * 2f, new Color(0.7f, 0.85f, 1f)));
        }

        public void SetPuppet(bool on)
        {
            if (IsPuppet == on) return;
            IsPuppet = on;
            if (on)
            {
                _replay.Abort();
                _busy = false;
                if (_agent.enabled) { Stop(); _agent.updatePosition = false; _agent.updateRotation = false; }
                return;
            }
            _replay.Abort();
            if (_agent.enabled) { _agent.updatePosition = true; _agent.updateRotation = true; if (_agent.isOnNavMesh) _agent.Warp(transform.position); }
        }

        public void PuppetPhase(int phase, bool flag)
        {
            if (!IsPuppet || _health.IsDead) return;
            while (Phase < phase && Phase < 3)
            {
                _replay.Abort();
                _visual?.SetTelegraph(0f);
                CameraShake.Shake(0.8f);
                CompleteTransition();
            }
        }

        // ---------- Co-op: con rối (T18) ----------
        private readonly BossActionReplay _replay = new();
        private SeededRandom _rng = new(1);
        private Health _puppetTarget;

        public bool IsPuppet { get; private set; }
        public bool PhaseFlag => false;
        public event Action<byte, Vector3, int> SkillCue;

        /// <summary>Master bắt đầu chiêu <paramref name="id"/>: gieo seed riêng của chiêu (để con rối diễn y hệt) rồi gửi cue.</summary>
        private void BeginCue(int id)
        {
            if (IsPuppet) return;
            int seed = Random.Range(1, int.MaxValue);
            _rng = new SeededRandom(seed);
            Health t = _perception != null ? _perception.Target : null;
            SkillCue?.Invoke((byte)id, t != null ? t.transform.position : transform.position, seed);
        }

        public void PuppetCue(byte id, Vector3 point, int seed)
        {
            if (!IsPuppet || !_active || _health.IsDead) return;
            _rng = new SeededRandom(seed);
            _puppetTarget = NearestPlayer(point);
            _replay.Start(id);
        }

        private static Health NearestPlayer(Vector3 point)
        {
            Health best = null;
            float bestD = float.PositiveInfinity;
            foreach (Health p in CombatRegistry.Players)
            {
                if (p == null || p.IsDead) continue;
                float d = (p.transform.position - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private Vector2 InsideUnitCircle()
        {
            float a = _rng.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(_rng.Value);
            return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }


        // ---------- Khác ----------
        public bool ApplyStun(float duration)
        {
            // Boss chỉ choáng ngắn (≤ 0,5 s); không choáng khi đang trên trần hoặc đang bắn tia.
            if (_health.IsDead || _hidden || _beams.Count > 0) return false;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + Mathf.Min(duration, 0.5f));
            return true;
        }

        private void OnDied(Health _)
        {
            Stop();
            BiteAbort();
            LungeAbort();
            CeilingAbort();
            BeamAbort();
            foreach (FallingCrystal f in _drops) if (f != null) f.Cancel();
            _drops.Clear();
            _visual?.PlayDeath(1.2f);
            CameraShake.Shake(1f);
            _tree.Unregister();
        }

        private void HideCone()
        {
            if (_cone != null) _cone.Hide();
            _cone = null;
        }

        private static void DamageCone(Vector3 origin, Vector3 dir, float radius, float angle, DamageInfo template)
        {
            foreach (Hurtbox hb in AreaDamage.Query(origin, radius, PhysicsLayers.PlayerHurtboxMask, Team.Enemy).ToArray())
            {
                if (!ConeTelegraph.InCone(origin, dir, radius, angle, hb.Health.transform.position)) continue;
                DamageInfo info = template;
                Vector3 d = hb.Health.transform.position - origin;
                d.y = 0f;
                info.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : dir;
                info.HitPoint = hb.transform.position + Vector3.up;
                hb.ReceiveHit(info);
            }
        }

        private void Stop()
        {
            if (!_agent.enabled || !_agent.isOnNavMesh) return;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        private void Face(Vector3 dir)
        {
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 720f * Time.deltaTime);
        }

        private Vector3 DirTo(Health h)
        {
            if (h == null) return transform.forward;
            Vector3 d = h.transform.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }

        private float Distance(Health h) => Flat(h.transform.position - transform.position);

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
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

    internal static class ListCopyExtensions
    {
        /// <summary>Bản sao để duyệt khi danh sách gốc có thể đổi trong vòng lặp (kích nổ pha lê).</summary>
        public static T[] ToArrayCopy<T>(this IReadOnlyList<T> list)
        {
            var a = new T[list.Count];
            for (int i = 0; i < a.Length; i++) a[i] = list[i];
            return a;
        }
    }
}
