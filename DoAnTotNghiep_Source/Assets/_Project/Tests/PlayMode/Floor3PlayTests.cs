#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Attacks;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Hazards;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T13 – Tầng 3: rễ đâm, vũng nhựa, Mẹ Đẻ Mốc (tối đa 4 con, con vào nhóm), Cung Thủ Rễ chui đất, Trái Tim Mốc 3 phase.</summary>
    public class Floor3PlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string Enemies = "Assets/_Project/Prefabs/Enemies/";
        private const string Hazards = "Assets/_Project/Prefabs/Hazards/";

        private sealed class TestInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private sealed class TestGroup : IEnemyGroup
        {
            public readonly List<EnemyBrain> Members = new();
            public void Register(EnemyBrain enemy) { if (!Members.Contains(enemy)) Members.Add(enemy); enemy.Group = this; }
        }

        private GameObject _ground, _player, _extra;
        private Health _playerHealth;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            AttackTokens.Clear();
            EnemyScaling.Set(1f, 1f);
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.layer = PhysicsLayers.Environment;
            _ground.transform.localScale = new Vector3(30f, 1f, 30f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            var surface = _ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();

            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, -2f), Quaternion.identity);
            var input = _player.AddComponent<TestInput>();
            input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(input);
            _playerHealth = _player.GetComponent<Health>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_extra != null) Object.Destroy(_extra);
            Object.Destroy(_player);
            Object.Destroy(_ground);
            PoolService.ClearAll();
            yield return null;
        }

        private static GameObject Spawn(string prefab, Vector3 pos) =>
            PoolService.Spawn(AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + prefab + ".prefab"), pos, Quaternion.identity);

        private static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float until = Time.time + timeout;
            while (!cond() && Time.time < until) yield return null;
        }

        private static Health Dummy(Vector3 pos)
        {
            var go = new GameObject("EnemyDummy");
            go.transform.position = pos;
            var h = go.AddComponent<Health>();
            h.Team = Team.Enemy;
            h.SetMaxHealth(200, true);
            var hb = new GameObject("Hurtbox") { layer = PhysicsLayers.EnemyHurtbox };
            hb.transform.SetParent(go.transform, false);
            var col = hb.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = Vector3.up * 0.6f;
            col.radius = 0.5f;
            hb.AddComponent<Hurtbox>();
            return h;
        }

        [UnityTest]
        public IEnumerator RootSpike_EruptsAfterWarning_HurtsPlayerAndEnemies()
        {
            Health dummy = Dummy(new Vector3(0.6f, 0f, -2f));
            _extra = dummy.gameObject;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Hazards + "PF_Hazard_RootSpike_Pooled.prefab");
            RootSpike spike = PoolService.Spawn(prefab, new Vector3(0f, 0f, -2f), Quaternion.identity).GetComponent<RootSpike>();
            int before = _playerHealth.Current;
            spike.Erupt(0.4f, 1.3f, RootSpike.Damage(null, Team.Neutral, 15f), hitsEnemies: true);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(before, _playerHealth.Current, "Chưa đâm trong lúc báo trước");
            yield return new WaitForSeconds(0.35f);
            Assert.Less(_playerHealth.Current, before, "Rễ đâm trúng người chơi");
            Assert.Less(dummy.Current, dummy.Max, "Bẫy rễ trúng cả quái");
        }

        [UnityTest]
        public IEnumerator RootSpikeTrap_FiresRepeatedly_WhenPlayerNear()
        {
            Time.timeScale = 4f;
            var trap = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Hazards + "PF_Hazard_RootSpikeTrap.prefab"), new Vector3(3f, 0f, 3f), Quaternion.identity);
            _extra = trap;
            RootSpike spike = trap.GetComponent<RootSpike>();
            yield return WaitUntil(() => spike.Eruptions >= 2, 16f);
            Assert.GreaterOrEqual(spike.Eruptions, 2, "Bẫy đặt sẵn đâm lặp lại");
        }

        [UnityTest]
        public IEnumerator SapPuddle_SlowsPlayer()
        {
            var go = new GameObject("Sap");
            _extra = go;
            go.transform.position = new Vector3(0f, 0f, -2f);
            go.AddComponent<SapPuddle>();
            yield return null;
            yield return null;
            var status = _player.GetComponent<StatusEffectHandler>();
            Assert.AreEqual(0.6f, status.SpeedMultiplier, 0.01f, "Vũng nhựa: chậm 40%");
            _player.GetComponent<PlayerController>().Teleport(new Vector3(8f, 0.05f, 8f));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1f, status.SpeedMultiplier, 0.01f, "Ra khỏi vũng thì hết chậm");
        }

        [UnityTest]
        public IEnumerator MotherMold_BirthsSlimes_CappedAtFour_IntoGroup()
        {
            _player.GetComponent<Invulnerability>().PushLock();
            Time.timeScale = 4f;
            GameObject mother = Spawn("PF_Enemy_MotherMold", new Vector3(0f, 0f, 4f));
            var group = new TestGroup();
            group.Register(mother.GetComponent<EnemyBrain>());
            var brood = mother.GetComponent<MotherMoldBrood>();
            yield return WaitUntil(() => brood.Births >= 2, 12f);
            Assert.GreaterOrEqual(brood.Births, 2, "Đẻ Slime Mốc");
            yield return new WaitForSeconds(16f);
            Assert.LessOrEqual(brood.AliveChildren, 4, "Tối đa 4 con đang sống");
            Assert.AreEqual(4, brood.AliveChildren);
            Assert.AreEqual(4, brood.Births, "Đủ 4 con thì ngừng đẻ");
            Assert.AreEqual(5, group.Members.Count, "Con đăng ký vào cùng nhóm (phải giết hết mới dọn phòng)");
        }

        [UnityTest]
        public IEnumerator RootArcher_BurrowsEmergesElsewhere_AndFiresVolley()
        {
            _player.GetComponent<Invulnerability>().PushLock();
            GameObject archer = Spawn("PF_Enemy_RootArcher", new Vector3(0f, 0f, 6f));
            var attack = archer.GetComponent<RootArcherAttack>();
            Vector3 start = archer.transform.position;
            bool sawUnderground = false;
            float until = Time.time + 10f;
            while (attack.Volleys == 0 && Time.time < until)
            {
                sawUnderground |= attack.IsUnderground;
                yield return null;
            }
            Assert.IsTrue(sawUnderground, "Chui xuống đất trước khi bắn");
            Assert.GreaterOrEqual(attack.Volleys, 1, "Bắn loạt mũi tên");
            Assert.Greater(Vector3.Distance(start, archer.transform.position), 1f, "Trồi lên chỗ khác");
        }

        [UnityTest]
        public IEnumerator HeartOfMold_ThreePhases_Completes()
        {
            _player.GetComponent<Invulnerability>().PushLock();
            _player.GetComponent<PlayerController>().Teleport(new Vector3(0f, 0.05f, -8f));
            Time.timeScale = 2f;
            var encGo = new GameObject("HeartEncounter");
            _extra = encGo;
            encGo.SetActive(false);
            var enc = encGo.AddComponent<BossEncounter>();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(BossEncounter).GetField("_bossPrefab", flags).SetValue(enc, AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + "PF_Boss_HeartOfMold.prefab"));
            typeof(BossEncounter).GetField("_introDelay", flags).SetValue(enc, 0.1f);
            encGo.SetActive(true);
            enc.Configure(null, 1);
            bool completed = false;
            enc.Completed += () => completed = true;
            enc.BeginEncounter();
            yield return new WaitForSeconds(0.3f);
            var boss = (HeartOfMoldBoss)enc.Boss;
            Assert.IsTrue(boss.IsActive);
            Assert.AreEqual(2800, boss.Health.Max);

            yield return WaitUntil(() => boss.SpikeLinesCast > 0, 6f);
            Assert.Greater(boss.SpikeLinesCast, 0, "Phase 1: rễ đâm theo hàng");

            Hit(boss.Health, boss.Health.Current - 0.59f * 2800f);
            yield return WaitUntil(() => boss.Phase == 2, 3f);
            Assert.AreEqual(2, boss.Phase, "Còn 60% → phase 2");
            yield return WaitUntil(() => boss.AliveSummons > 0 && boss.OrbsFired > 0, 12f);
            Assert.Greater(boss.AliveSummons, 0, "Phase 2: triệu hồi quái Tầng 1–2");
            Assert.Greater(boss.OrbsFired, 0, "Phase 2: đạn mốc xoắn ốc");

            Hit(boss.Health, boss.Health.Current - 0.24f * 2800f);
            yield return WaitUntil(() => boss.Phase == 3, 3f);
            Assert.AreEqual(3, boss.Phase, "Còn 25% → phase 3");
            Assert.IsTrue(boss.Ring.IsActive, "Phase 3: vòng mốc");
            float r0 = boss.Ring.Radius;
            _player.GetComponent<PlayerController>().Teleport(new Vector3(0f, 0.05f, -12f)); // sát mép phòng: sắp nằm ngoài vòng
            _player.GetComponent<Invulnerability>().PopLock();
            int hp = _playerHealth.Current;
            yield return null;
            Assert.IsTrue(boss.Ring.IsOutside(_player.transform.position), "Đứng sát mép phòng = ngoài vòng mốc");
            yield return new WaitForSeconds(3f);
            Assert.Less(boss.Ring.Radius, r0, "Vòng mốc co dần");
            Assert.Less(_playerHealth.Current, hp, "Đứng ngoài vòng mốc mất máu (bị đẩy về phía tâm)");
            _player.GetComponent<Invulnerability>().PushLock();

            Hit(boss.Health, 99999f);
            yield return WaitUntil(() => completed, 5f);
            Assert.IsTrue(completed, "Hạ boss → trận kết thúc");
            Assert.AreEqual(0, boss.AliveSummons, "Quái triệu hồi chết theo boss");
            Assert.IsFalse(boss.Ring.IsActive);
        }

        private void Hit(Health h, float amount) => h.ApplyDamage(DamageInfo.Simple(Mathf.Max(1f, amount), Team.Player, _player));
    }
}
#endif
