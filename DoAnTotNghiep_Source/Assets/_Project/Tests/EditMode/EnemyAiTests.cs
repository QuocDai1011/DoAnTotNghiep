using System.Collections.Generic;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.FSM;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>Kiểm tra bảng chuyển trạng thái của quái thường (TDD mục 5, mục test FSM).</summary>
    public class EnemyFsmTests
    {
        private sealed class FakeState : IState
        {
            public readonly string Name;
            public int Entered, Exited;
            public FakeState(string name) => Name = name;
            public void Enter() => Entered++;
            public void Tick(float dt) { }
            public void Exit() => Exited++;
            public override string ToString() => Name;
        }

        private sealed class FakeConditions : IEnemyConditions
        {
            public bool IsDead { get; set; }
            public bool IsStunned { get; set; }
            public bool SpawnFinished { get; set; }
            public bool HasTarget { get; set; }
            public bool InAttackRange { get; set; }
            public bool TooClose { get; set; }
            public bool FarEnough { get; set; }
            public bool TokenAvailable { get; set; } = true;
            public bool TryAcquireAttackToken() => TokenAvailable;
            public bool AttackFinished { get; set; }
            public bool CooldownFinished { get; set; }
        }

        private EnemyStateSet _s;
        private FakeConditions _c;
        private StateMachine _sm;

        [SetUp]
        public void SetUp()
        {
            _s = new EnemyStateSet
            {
                Spawn = new FakeState("Spawn"), Patrol = new FakeState("Patrol"), Chase = new FakeState("Chase"),
                Attack = new FakeState("Attack"), Cooldown = new FakeState("Cooldown"), Retreat = new FakeState("Retreat"),
                Stunned = new FakeState("Stunned"), Dead = new FakeState("Dead"),
            };
            _c = new FakeConditions();
            _sm = EnemyFsm.Build(_s, _c);
        }

        private IEnumerable<IState> AllStates() => new[] { _s.Spawn, _s.Patrol, _s.Chase, _s.Attack, _s.Cooldown, _s.Retreat, _s.Stunned, _s.Dead };

        [Test]
        public void StartsInSpawn() => Assert.AreSame(_s.Spawn, _sm.Current);

        [Test]
        public void CanDieFromEveryState()
        {
            foreach (IState state in AllStates())
            {
                _c.IsDead = false;
                _sm.SetState(state);
                _c.IsDead = true;
                _sm.Tick(0.1f);
                Assert.AreSame(_s.Dead, _sm.Current, $"Không chết được từ trạng thái {state}");
            }
        }

        [Test]
        public void DeadIsFinal_EvenIfStunned()
        {
            _c.IsDead = true;
            _c.IsStunned = true;
            _sm.Tick(0.1f);
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Dead, _sm.Current);
        }

        [Test]
        public void CanBeStunnedFromEveryLivingState()
        {
            foreach (IState state in AllStates())
            {
                if (state == _s.Dead) continue;
                _c.IsStunned = false;
                _sm.SetState(state);
                _c.IsStunned = true;
                _sm.Tick(0.1f);
                Assert.AreSame(_s.Stunned, _sm.Current, $"Không bị choáng từ {state}");
            }
        }

        [Test]
        public void CooldownFinished_ReturnsToChase()
        {
            _sm.SetState(_s.Cooldown);
            _c.HasTarget = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Cooldown, _sm.Current, "Chưa hết hồi chiêu thì phải đứng yên");
            _c.CooldownFinished = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Chase, _sm.Current);
        }

        [Test]
        public void FullAttackLoop_FollowsDiagram()
        {
            _c.SpawnFinished = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Patrol, _sm.Current, "Xuất hiện → Tuần tra");
            _c.HasTarget = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Chase, _sm.Current, "Thấy mục tiêu → Truy đuổi");
            _c.InAttackRange = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Attack, _sm.Current, "Trong tầm → Tấn công");
            _c.AttackFinished = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Cooldown, _sm.Current, "Ra đòn xong → Hồi chiêu");
        }

        [Test]
        public void NoAttackToken_StaysInChase()
        {
            _sm.SetState(_s.Chase);
            _c.HasTarget = true;
            _c.InAttackRange = true;
            _c.TokenAvailable = false;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Chase, _sm.Current);
        }

        [Test]
        public void RangedTooClose_RetreatsThenReturnsToChase()
        {
            _sm.SetState(_s.Chase);
            _c.HasTarget = true;
            _c.TooClose = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Retreat, _sm.Current);
            _c.TooClose = false;
            _c.FarEnough = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Chase, _sm.Current);
        }

        [Test]
        public void StunEnds_ReturnsToChaseOrPatrol()
        {
            _sm.SetState(_s.Stunned);
            _c.HasTarget = true;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Chase, _sm.Current);

            _sm.SetState(_s.Stunned);
            _c.HasTarget = false;
            _sm.Tick(0.1f);
            Assert.AreSame(_s.Patrol, _sm.Current);
        }

        [Test]
        public void ForceState_ReentersSameState()
        {
            var spawn = (FakeState)_s.Spawn;
            int before = spawn.Entered;
            _sm.ForceState(_s.Spawn);
            Assert.AreEqual(before + 1, spawn.Entered);
            Assert.AreEqual(1, spawn.Exited);
        }
    }

    public class AttackTokenTests
    {
        [SetUp] public void SetUp() => AttackTokens.Clear();
        [TearDown] public void TearDown() => AttackTokens.Clear();

        [Test]
        public void AtMostTwoMeleeAttackersPerTarget()
        {
            object player = new(), a = new(), b = new(), c = new();
            Assert.IsTrue(AttackTokens.TryAcquire(player, a));
            Assert.IsTrue(AttackTokens.TryAcquire(player, b));
            Assert.IsFalse(AttackTokens.TryAcquire(player, c));
            Assert.IsTrue(AttackTokens.TryAcquire(player, a), "Đã giữ vé thì xin lại vẫn được");
            Assert.AreEqual(2, AttackTokens.CountFor(player));

            AttackTokens.Release(player, a);
            Assert.IsTrue(AttackTokens.TryAcquire(player, c));
        }

        [Test]
        public void ReleaseAll_FreesEveryTarget()
        {
            object p1 = new(), p2 = new(), a = new();
            AttackTokens.TryAcquire(p1, a);
            AttackTokens.TryAcquire(p2, a);
            AttackTokens.ReleaseAll(a);
            Assert.AreEqual(0, AttackTokens.CountFor(p1));
            Assert.AreEqual(0, AttackTokens.CountFor(p2));
        }

        [Test]
        public void TokensArePerTarget()
        {
            object p1 = new(), p2 = new(), a = new(), b = new(), c = new();
            AttackTokens.TryAcquire(p1, a);
            AttackTokens.TryAcquire(p1, b);
            Assert.IsTrue(AttackTokens.TryAcquire(p2, c));
        }
    }

    public class TargetAndAimTests
    {
        [Test]
        public void TargetScore_CloserWins_AggroCanOverride()
        {
            Assert.Greater(Perception.Score(2f, 0f), Perception.Score(6f, 0f));
            // Người ở xa nhưng vừa gây 50% máu quái được ưu tiên hơn người đứng gần mà không đánh.
            Assert.Greater(Perception.Score(6f, 0.5f), Perception.Score(3f, 0f));
        }

        [Test]
        public void AimAssist_SnapsTowardEnemyInsideCone()
        {
            var targets = new List<Vector3> { new(1f, 0f, 5f) }; // lệch ~11° so với hướng +z
            Vector2 aim = AimAssist.Apply(Vector3.zero, Vector2.up, targets, 20f, 9f, 1f);
            Assert.AreEqual(Vector2.Angle(new Vector2(1f, 5f), aim), 0f, 0.5f);
        }

        [Test]
        public void AimAssist_IgnoresEnemyOutsideConeOrRange()
        {
            var outside = new List<Vector3> { new(5f, 0f, 1f), new(0f, 0f, 20f) };
            Vector2 aim = AimAssist.Apply(Vector3.zero, Vector2.up, outside, 20f, 9f, 1f);
            Assert.AreEqual(0f, Vector2.Angle(Vector2.up, aim), 0.01f);
        }

        [Test]
        public void AimAssist_PrefersSmallestAngle()
        {
            var targets = new List<Vector3> { new(1.5f, 0f, 4f), new(0.2f, 0f, 6f) };
            Vector2 aim = AimAssist.Apply(Vector3.zero, Vector2.up, targets, 25f, 9f, 1f);
            Assert.AreEqual(0f, Vector2.Angle(new Vector2(0.2f, 6f), aim), 0.5f);
        }
    }
}
