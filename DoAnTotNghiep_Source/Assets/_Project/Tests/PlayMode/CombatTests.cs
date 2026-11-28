using System.Collections;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    public class HealthTests
    {
        private GameObject _go;
        private Health _health;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Target");
            _go.AddComponent<Invulnerability>();
            _health = _go.AddComponent<Health>();
            _health.SetMaxHealth(100, refill: true);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_go);

        [Test]
        public void Damage_ReducesHealth_AndPublishesEvent()
        {
            int events = 0;
            System.Action<HealthDamaged> handler = e => { if (e.Target == _health) events++; };
            EventBus.Subscribe(handler);
            DamageResult r = _health.ApplyDamage(DamageInfo.Simple(30f));
            EventBus.Unsubscribe(handler);

            Assert.AreEqual(30, r.Amount);
            Assert.AreEqual(70, _health.Current);
            Assert.AreEqual(1, events);
        }

        [Test]
        public void Invulnerable_BlocksDamage()
        {
            _go.GetComponent<Invulnerability>().Grant(1f);
            DamageResult r = _health.ApplyDamage(DamageInfo.Simple(30f));
            Assert.IsTrue(r.Blocked);
            Assert.AreEqual(100, _health.Current);
        }

        [Test]
        public void Death_FiresOnce_AndIgnoresFurtherDamage()
        {
            int deaths = 0;
            _health.Died += _ => deaths++;
            _health.ApplyDamage(DamageInfo.Simple(150f));
            _health.ApplyDamage(DamageInfo.Simple(10f));
            Assert.IsTrue(_health.IsDead);
            Assert.AreEqual(0, _health.Current);
            Assert.AreEqual(1, deaths);
        }

        [Test]
        public void Heal_ClampsAtMax()
        {
            _health.ApplyDamage(DamageInfo.Simple(20f));
            Assert.AreEqual(20, _health.Heal(50));
            Assert.AreEqual(100, _health.Current);
        }

        [Test]
        public void Reducers_UseLargestValue()
        {
            _health.AddReducer(new FixedReducer(0.3f));
            _health.AddReducer(new FixedReducer(0.7f));
            DamageResult r = _health.ApplyDamage(DamageInfo.Simple(100f));
            Assert.AreEqual(30, r.Amount); // 70% thắng, không cộng thành 100%
        }

        private sealed class FixedReducer : IDamageReducer
        {
            private readonly float _value;
            public FixedReducer(float value) => _value = value;
            public float GetReduction(in DamageInfo info) => _value;
        }
    }

    public class HitboxTests
    {
        private GameObject _attacker;
        private Hitbox _hitbox;
        private readonly System.Collections.Generic.List<GameObject> _spawned = new();

        [SetUp]
        public void SetUp()
        {
            _attacker = new GameObject("Attacker");
            _hitbox = _attacker.AddComponent<Hitbox>();
            _hitbox.Radius = 2f;
            _hitbox.ArcAngle = 120f;
            _hitbox.TargetLayers = PhysicsLayers.EnemyHurtboxMask;
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_attacker);
            foreach (var go in _spawned) Object.Destroy(go);
            _spawned.Clear();
        }

        private Health MakeTarget(Vector3 position, Team team = Team.Enemy)
        {
            var root = new GameObject("Target");
            root.transform.position = position;
            var health = root.AddComponent<Health>();
            health.Team = team;
            var hurt = new GameObject("Hurtbox") { layer = PhysicsLayers.EnemyHurtbox };
            hurt.transform.SetParent(root.transform, false);
            var col = hurt.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1f, 0f);
            col.height = 2f;
            col.radius = 0.4f;
            hurt.AddComponent<Hurtbox>();
            _spawned.Add(root);
            return health;
        }

        private static DamageInfo Hit(float dmg) => DamageInfo.Simple(dmg, Team.Player);

        [UnityTest]
        public IEnumerator HitsTargetInFront_NotBehind()
        {
            Health front = MakeTarget(new Vector3(0f, 0f, 1.5f));
            Health behind = MakeTarget(new Vector3(0f, 0f, -1.5f));
            yield return new WaitForFixedUpdate();

            _hitbox.Begin(Hit(10f));
            _hitbox.End();

            Assert.AreEqual(90, front.Current);
            Assert.AreEqual(100, behind.Current);
        }

        [UnityTest]
        public IEnumerator SameActivation_DoesNotHitTwice()
        {
            Health target = MakeTarget(new Vector3(0f, 0f, 1f));
            yield return new WaitForFixedUpdate();

            _hitbox.Begin(Hit(10f));
            _hitbox.Sweep();
            _hitbox.Sweep();
            yield return null; // Update cũng quét
            _hitbox.End();
            Assert.AreEqual(90, target.Current);

            _hitbox.Begin(Hit(10f)); // nhát mới thì trúng lại
            _hitbox.End();
            Assert.AreEqual(80, target.Current);
        }

        [UnityTest]
        public IEnumerator DoesNotHitSameTeam()
        {
            Health ally = MakeTarget(new Vector3(0f, 0f, 1f), Team.Player);
            yield return new WaitForFixedUpdate();
            _hitbox.Begin(Hit(10f));
            _hitbox.End();
            Assert.AreEqual(100, ally.Current);
        }

        [UnityTest]
        public IEnumerator OutOfRange_IsMissed()
        {
            Health far = MakeTarget(new Vector3(0f, 0f, 4f));
            yield return new WaitForFixedUpdate();
            _hitbox.Begin(Hit(10f));
            _hitbox.End();
            Assert.AreEqual(100, far.Current);
        }
    }

    public class HitStopTests
    {
        [UnityTest]
        public IEnumerator FreezesThenRestoresTimeScale()
        {
            Time.timeScale = 1f;
            HitStop.Trigger(0.08f);
            Assert.AreEqual(0f, Time.timeScale);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(HitStop.IsActive);
        }

        [UnityTest]
        public IEnumerator OverlappingTriggers_UseLatestEnd()
        {
            Time.timeScale = 1f;
            HitStop.Trigger(0.05f);
            HitStop.Trigger(0.2f);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(0f, Time.timeScale, "Vẫn dừng vì lần gọi sau dài hơn.");
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(1f, Time.timeScale);
        }
    }
}
