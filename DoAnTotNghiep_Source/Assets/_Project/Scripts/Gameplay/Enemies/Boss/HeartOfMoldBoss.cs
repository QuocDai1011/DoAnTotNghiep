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
    /// Boss cuối – Trái Tim Mốc (GDD mục 5), 2.800 máu, đứng yên giữa phòng, không bị đẩy lùi. Đổi phase ở 60% và 25% (gầm + bất tử 0,5 s):
    /// - Phase 1: rễ đâm từ dưới đất theo hàng về phía người chơi (vòng đỏ nối đuôi nhau), xen kẽ 3 hàng tỏa quạt.
    /// - Phase 2: thêm triệu hồi quái Tầng 1–2 (mỗi 12 s 2 con, tối đa 4) và đạn mốc xoắn ốc.
    /// - Phase 3: vòng mốc co dần từ mép phòng vào (đứng ngoài vòng mất máu); mọi đòn hồi nhanh gấp đôi.
    /// Hạ boss: mọi quái triệu hồi chết theo.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class HeartOfMoldBoss : MonoBehaviour, IBossController, IStunnable, IPuppetBoss
    {
        public const string BossName = "Trái Tim Mốc";
        public const string BossId = "boss.heart_of_mold";

        [Header("Tham chiếu")]
        [SerializeField] private Transform _visualRoot;
        [SerializeField] private RootSpike _spikePrefab;
        [SerializeField] private Attacks.EnemyProjectile _orbPrefab;
        [SerializeField] private MoldRing _ring;
        [SerializeField] private EnemyBrain[] _summons;
        [SerializeField] private GameObject _summonVfx;

        [Header("Phase")]
        [SerializeField, Range(0.05f, 0.95f)] private float _phase2Threshold = 0.6f;
        [SerializeField, Range(0.05f, 0.95f)] private float _phase3Threshold = 0.25f;
        [SerializeField] private float _transitionInvulnerable = 0.5f;
        [Tooltip("Phase 3: mọi hồi chiêu nhân với hệ số này (0,5 = nhanh gấp đôi).")]
        [SerializeField] private float _phase3CooldownFactor = 0.5f;

        [Header("Rễ đâm theo hàng")]
        [SerializeField] private float _lineCooldown = 3.5f;
        [SerializeField] private float _fanCooldown = 9f;
        [SerializeField] private int _lineCount = 9;
        [SerializeField] private float _lineSpacing = 1.5f;
        [SerializeField] private float _lineStart = 3f;
        [SerializeField] private float _spikeRadius = 1.1f;
        [SerializeField] private float _spikeWarn = 0.8f;
        [SerializeField] private float _spikeStep = 0.09f;
        [SerializeField] private float _spikeDamage = 18f;

        [Header("Phase 2: triệu hồi + xoắn ốc")]
        [SerializeField] private float _summonCooldown = 12f;
        [SerializeField] private int _summonPerCast = 2;
        [SerializeField] private int _summonMax = 4;
        [SerializeField] private float _spiralCooldown = 7f;
        [SerializeField] private float _spiralDuration = 3f;
        [SerializeField] private float _spiralRate = 0.1f;
        [SerializeField] private int _spiralArms = 3;
        [SerializeField] private float _spiralTurnSpeed = 140f;
        [SerializeField] private float _orbSpeed = 6f;
        [SerializeField] private float _orbRange = 14f;
        [SerializeField] private float _orbDamage = 10f;

        [Header("Phase 3: vòng mốc")]
        [SerializeField] private float _ringStart = 11.5f;
        [SerializeField] private float _ringEnd = 5f;
        [SerializeField] private float _ringShrinkTime = 18f;
        [SerializeField] private float _ringDamage = 8f;

        private Health _health;
        private Invulnerability _invulnerable;
        private Perception _perception;
        private EnemyVisual _visual;
        private BehaviorTree _tree;
        private Vector3 _home;
        private bool _active, _busy;
        private float _stunUntil, _timer;
        private readonly List<EnemyBrain> _summoned = new();

        public string DisplayName => BossName;
        public string Id => BossId;
        public float[] PhaseThresholds => new[] { _phase2Threshold, _phase3Threshold };
        public int Phase { get; private set; } = 1;
        public bool IsActive => _active;
        public BehaviorTree Tree => _tree;
        public Health Health => _health;
        public Health Target => IsPuppet ? _puppetTarget : (_perception != null ? _perception.Target : null);
        public string CurrentAction { get; private set; } = "-";
        public MoldRing Ring => _ring;
        public int SpikeLinesCast { get; private set; }
        public int OrbsFired { get; private set; }

        public int AliveSummons
        {
            get
            {
                _summoned.RemoveAll(s => s == null || !s.isActiveAndEnabled || s.IsDead);
                return _summoned.Count;
            }
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _invulnerable = GetComponent<Invulnerability>();
            _perception = GetComponent<Perception>();
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_spikePrefab != null) PoolService.Prewarm(_spikePrefab.gameObject, _lineCount * 3);
            if (_orbPrefab != null) PoolService.Prewarm(_orbPrefab.gameObject, 24);
            if (_summons != null)
                foreach (EnemyBrain s in _summons) if (s != null) PoolService.Prewarm(s.gameObject, 2);
            if (_ring != null) _ring.gameObject.SetActive(false);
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
            _visual?.PlaySpawn(1f);
            _tree.Register();
        }

        // ===================== Behavior Tree =====================

        private BehaviorTree BuildTree()
        {
            float f = _phase3CooldownFactor;
            var root = new Selector("Gốc",
                new Sequence("Đã chết",
                    new Condition("Hết máu?", () => _health.IsDead),
                    new ActionNode("Nằm im", _ => BtStatus.Running)),
                new Sequence("Bị choáng",
                    new Condition("Đang choáng?", () => Time.time < _stunUntil),
                    new ActionNode("Đứng yên", _ => BtStatus.Running)),
                new Sequence("Đổi phase",
                    new Condition("Máu vượt ngưỡng phase kế?", NeedsTransition),
                    new ActionNode("Gầm + bất tử 0,5 s, phase += 1", TransitionTick, TransitionEnter)),
                new Sequence("Phase 3",
                    new Condition("Phase == 3?", () => Phase == 3),
                    new Selector("Phase 3: nhanh gấp đôi",
                        Try("Triệu hồi", CanSummon, new Cooldown("Hồi 6 s", _summonCooldown * f, Act("Triệu hồi quái Tầng 1–2", SummonTick, SummonEnter, null))),
                        Try("Xoắn ốc", HasTarget, new Cooldown("Hồi 3,5 s", _spiralCooldown * f, Act("Đạn mốc xoắn ốc", SpiralTick, SpiralEnter, null))),
                        Try("Rễ tỏa quạt", HasTarget, new Cooldown("Hồi 4,5 s", _fanCooldown * f, Act("3 hàng rễ tỏa quạt", RootsTick, () => RootsEnter(3), null))),
                        Try("Rễ theo hàng", HasTarget, new Cooldown("Hồi 1,75 s", _lineCooldown * f, Act("Rễ đâm theo hàng", RootsTick, () => RootsEnter(1), null))),
                        Idle())),
                new Sequence("Phase 2",
                    new Condition("Phase == 2?", () => Phase == 2),
                    new Selector("Phase 2: chọn",
                        Try("Triệu hồi", CanSummon, new Cooldown("Hồi 12 s", _summonCooldown, Act("Triệu hồi quái Tầng 1–2", SummonTick, SummonEnter, null))),
                        Try("Xoắn ốc", HasTarget, new Cooldown("Hồi 7 s", _spiralCooldown, Act("Đạn mốc xoắn ốc", SpiralTick, SpiralEnter, null), initialDelay: 0f)),
                        Try("Rễ theo hàng", HasTarget, new Cooldown("Hồi 5 s", _lineCooldown + 1.5f, Act("Rễ đâm theo hàng", RootsTick, () => RootsEnter(1), null))),
                        Idle())),
                new Selector("Phase 1",
                    Try("Rễ tỏa quạt", HasTarget, new Cooldown("Hồi 9 s", _fanCooldown, Act("3 hàng rễ tỏa quạt", RootsTick, () => RootsEnter(3), null), initialDelay: 4f)),
                    Try("Rễ theo hàng", HasTarget, new Cooldown("Hồi 3,5 s", _lineCooldown, Act("Rễ đâm theo hàng", RootsTick, () => RootsEnter(1), null), initialDelay: 1f)),
                    Idle()));
            return new BehaviorTree(BossName, root);
        }

        private BtNode Idle() => new ActionNode("Đập nhịp (chờ)", _ => { FaceTarget(Time.deltaTime); return BtStatus.Running; });

        private BtNode Try(string name, Func<bool> when, BtNode node) =>
            new Sequence(name, new Condition(name + ": rảnh?", () => !_busy && when()), node);

        private ActionNode Act(string name, Func<float, BtStatus> tick, Action enter, Action abort)
        {
            BtStatus T(float dt)
            {
                BtStatus s = tick(dt);
                if (s != BtStatus.Running) { _busy = false; CurrentAction = "-"; }
                return s;
            }
            void E() { _busy = true; CurrentAction = name; _timer = 0f; enter?.Invoke(); }
            void A() { _busy = false; CurrentAction = "-"; _visual?.SetTelegraph(0f); abort?.Invoke(); }
            int id = _replay.Register(T, E, A); // con rối diễn lại theo id
            return new ActionNode(name, T, () => { BeginCue(id); E(); }, A);
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (IsPuppet) { if (!_health.IsDead) _replay.Tick(dt); return; }
            if (!_health.IsDead && _perception != null) _perception.Tick(Time.time, dt);
            _tree.Tick(dt);
        }

        private bool HasTarget() => Target != null && !Target.IsDead;
        private bool CanSummon() => _summons != null && _summons.Length > 0 && AliveSummons < _summonMax;

        private bool NeedsTransition() =>
            (Phase == 1 && _health.Normalized <= _phase2Threshold) || (Phase == 2 && _health.Normalized <= _phase3Threshold);

        // ---------- Rễ đâm theo hàng ----------
        private int _lines;

        private void RootsEnter(int lines) => _lines = lines;

        private BtStatus RootsTick(float dt)
        {
            _timer += dt;
            const float windup = 0.5f;
            FaceTarget(dt);
            if (_lines > 0)
            {
                _visual?.SetTelegraph(Mathf.Clamp01(_timer / windup));
                if (_timer < windup) return BtStatus.Running;
                _visual?.SetTelegraph(0f);
                Vector3 baseDir = DirToTarget();
                for (int l = 0; l < _lines; l++)
                {
                    float angle = _lines == 1 ? 0f : Mathf.Lerp(-35f, 35f, l / (float)(_lines - 1));
                    SpikeLine(Quaternion.Euler(0f, angle, 0f) * baseDir);
                }
                _lines = 0;
            }
            return _timer >= windup + 0.4f ? BtStatus.Success : BtStatus.Running;
        }

        /// <summary>Một hàng rễ từ thân boss chạy thẳng ra, mỗi gốc rễ báo trước muộn hơn gốc trước một chút (sóng rễ lan đi).</summary>
        private void SpikeLine(Vector3 dir)
        {
            if (_spikePrefab == null) return;
            SpikeLinesCast++;
            DamageInfo d = RootSpike.Damage(gameObject, Team.Enemy, _spikeDamage);
            for (int i = 0; i < _lineCount; i++)
            {
                Vector3 p = transform.position + dir * (_lineStart + i * _lineSpacing);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.8f, NavMesh.AllAreas)) break; // chạm tường thì dừng
                RootSpike s = PoolService.Spawn(_spikePrefab, hit.position, Quaternion.Euler(0f, _rng.Range(0f, 360f), 0f));
                s.Erupt(_spikeWarn + i * _spikeStep, _spikeRadius, d, hitsEnemies: false);
            }
        }

        // ---------- Phase 2: triệu hồi ----------
        private bool _summonedThisCast;

        private void SummonEnter() => _summonedThisCast = false;

        private BtStatus SummonTick(float dt)
        {
            _timer += dt;
            const float windup = 0.9f;
            if (!_summonedThisCast)
            {
                _visual?.SetTelegraph(Mathf.Clamp01(_timer / windup));
                if (_timer < windup) return BtStatus.Running;
                _visual?.SetTelegraph(0f);
                _summonedThisCast = true;
                int count = Mathf.Min(_summonPerCast, _summonMax - AliveSummons);
                for (int i = 0; i < count; i++) Summon();
            }
            return _timer >= windup + 0.3f ? BtStatus.Success : BtStatus.Running;
        }

        private void Summon()
        {
            if (IsPuppet) return; // co-op: Master triệu hồi, ảnh chụp phòng gửi quái về
            EnemyBrain prefab = _summons[_rng.Range(0, _summons.Length)];
            if (prefab == null) return;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 dir = Quaternion.Euler(0f, _rng.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 p = _home + dir * _rng.Range(4f, 8f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                GameObject go = PoolService.Spawn(prefab.gameObject, hit.position, Quaternion.LookRotation(-dir));
                if (_summonVfx != null) PooledVfx.Play(_summonVfx, hit.position);
                if (go.TryGetComponent(out EnemyBrain brain)) _summoned.Add(brain);
                return;
            }
        }

        // ---------- Phase 2: đạn mốc xoắn ốc ----------
        private float _spiralAngle, _nextOrbAt;

        private void SpiralEnter()
        {
            _spiralAngle = _rng.Range(0f, 360f);
            _nextOrbAt = 0.4f;
        }

        private BtStatus SpiralTick(float dt)
        {
            _timer += dt;
            _visual?.SetTelegraph(_timer < 0.4f ? _timer / 0.4f : 0.3f);
            if (_timer < 0.4f) return BtStatus.Running;
            _spiralAngle += _spiralTurnSpeed * dt;
            while (_timer >= _nextOrbAt && _nextOrbAt < 0.4f + _spiralDuration)
            {
                FireOrbs();
                _nextOrbAt += _spiralRate;
            }
            if (_timer < 0.4f + _spiralDuration) return BtStatus.Running;
            _visual?.SetTelegraph(0f);
            return BtStatus.Success;
        }

        private void FireOrbs()
        {
            if (_orbPrefab == null) return;
            DamageInfo d = new() { Source = gameObject, SourceTeam = Team.Enemy, BaseDamage = _orbDamage, CritMultiplier = 1f, Knockback = 2f };
            for (int a = 0; a < _spiralArms; a++)
            {
                Vector3 dir = Quaternion.Euler(0f, _spiralAngle + a * 360f / _spiralArms, 0f) * Vector3.forward;
                Vector3 origin = transform.position + Vector3.up * 1.4f + dir * 2.8f;
                Attacks.EnemyProjectile p = PoolService.Spawn(_orbPrefab, origin, Quaternion.LookRotation(dir));
                p.Launch(dir, _orbSpeed, _orbRange, transform.position.y, d);
                OrbsFired++;
            }
        }

        // ---------- Đổi phase ----------
        private void TransitionEnter()
        {
            _timer = 0f;
            _busy = false;
            _invulnerable?.Grant(_transitionInvulnerable);
            _visual?.SetTelegraph(1f);
            CameraShake.Shake(0.9f);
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
            string text = Phase == 2 ? "Mốc lan rộng!" : "Lõi cây khép lại!";
            EventBus.Publish(new FloatingText(text, transform.position + Vector3.up * 3f, new Color(1f, 0.55f, 0.4f)));
            if (Phase == 3 && _ring != null)
            {
                var ringDamage = new DamageInfo { Source = gameObject, SourceTeam = Team.Enemy, BaseDamage = _ringDamage, CritMultiplier = 1f, Knockback = 4f };
                _ring.Begin(_home, _ringStart, _ringEnd, _ringShrinkTime, ringDamage);
            }
        }

        public void SetPuppet(bool on)
        {
            if (IsPuppet == on) return;
            IsPuppet = on;
            _replay.Abort();
            _busy = false;
        }

        public void PuppetPhase(int phase, bool flag)
        {
            if (!IsPuppet || _health.IsDead) return;
            while (Phase < phase && Phase < 3)
            {
                _replay.Abort();
                _visual?.SetTelegraph(0f);
                CameraShake.Shake(0.9f);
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
            if (_health.IsDead) return false;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + Mathf.Min(duration, 0.5f));
            return true;
        }

        private void OnDied(Health _)
        {
            _visual?.SetTelegraph(0f);
            _visual?.PlayDeath(1.5f);
            if (_ring != null) _ring.Stop();
            foreach (EnemyBrain s in _summoned.ToArray())
                if (!IsPuppet && s != null && s.isActiveAndEnabled && !s.IsDead)
                {
                    if (s.TryGetComponent(out SlimeSplit split)) split.SuppressNextSplit = true; // tan hẳn, không tách slime con
                    s.Health.ApplyDamage(DamageInfo.Simple(999999f, Team.Neutral, gameObject)); // lõi chết, mốc tan
                }
            _summoned.Clear();
            CameraShake.Shake(1.2f);
            _tree.Unregister();
        }

        private void FaceTarget(float dt)
        {
            Vector3 d = DirToTarget();
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 120f * dt);
        }

        private Vector3 DirToTarget()
        {
            if (Target == null) return transform.forward;
            Vector3 d = Target.transform.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }
    }
}
