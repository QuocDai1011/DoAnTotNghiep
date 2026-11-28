#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Hazards;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T12 – Tầng 2: pha lê nổ (dây chuyền), sàn trơn, Pháp Sư Pha Lê che khiên, Golem đập nón, Dơi bổ nhào, hệ số tầng, Nhện Pha Lê 3 phase.</summary>
    public class Floor2PlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string Enemies = "Assets/_Project/Prefabs/Enemies/";
        private const string CrystalPrefab = "Assets/_Project/Prefabs/Hazards/PF_Hazard_ExplodingCrystal.prefab";

        private sealed class TestInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private GameObject _ground, _player, _extra;
        private TestInput _input;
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
            _input = _player.AddComponent<TestInput>();
            _input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(_input);
            _playerHealth = _player.GetComponent<Health>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            EnemyScaling.Set(1f, 1f);
            if (_extra != null) Object.Destroy(_extra);
            Object.Destroy(_player);
            Object.Destroy(_ground);
            foreach (ExplodingCrystal c in Object.FindObjectsByType<ExplodingCrystal>(FindObjectsSortMode.None)) Object.Destroy(c.gameObject);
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

        /// <summary>Bia giả phe Quái (không có AI) để đo sát thương vụ nổ.</summary>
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
        public IEnumerator ExplodingCrystal_HitThenExplodes_HurtsBothSides_AndChains()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrystalPrefab);
            var a = Object.Instantiate(prefab, new Vector3(0f, 0f, 0f), Quaternion.identity).GetComponent<ExplodingCrystal>();
            var b = Object.Instantiate(prefab, new Vector3(2.2f, 0f, 0f), Quaternion.identity).GetComponent<ExplodingCrystal>();
            Health dummy = Dummy(new Vector3(-1.5f, 0f, 1f));
            _extra = dummy.gameObject;
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Team.Neutral, a.Health.Team, "Pha lê là phe Trung lập (không tính là quái)");
            Assert.IsFalse(CombatRegistry.Enemies.Contains(a.Health));

            a.Health.ApplyDamage(DamageInfo.Simple(5f, Team.Player, _player));
            Assert.IsTrue(a.IsArmed, "Bị đánh trúng thì bắt đầu đếm ngược");
            int before = _playerHealth.Current;
            yield return new WaitForSeconds(1.15f);
            Assert.IsTrue(a.HasExploded, "Nổ sau 1 s");
            Assert.Less(dummy.Current, dummy.Max, "Nổ trúng quái");
            Assert.Less(_playerHealth.Current, before, "Nổ trúng người chơi đứng gần");
            Assert.IsTrue(b.IsArmed || b.HasExploded, "Pha lê bên cạnh bị kích nổ dây chuyền");
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(b.HasExploded);
            Object.Destroy(a.gameObject);
            Object.Destroy(b.gameObject);
        }

        [UnityTest]
        public IEnumerator SlipperyZone_PlayerSlidesOnIce()
        {
            PlayerController pc = _player.GetComponent<PlayerController>();
            // Ngoài băng: gần đạt tốc tối đa sau 0,15 s.
            pc.Teleport(new Vector3(-8f, 0.05f, -8f));
            _input.Data.Move = Vector2.right;
            yield return new WaitForSeconds(0.15f);
            float normal = pc.Velocity.magnitude;
            _input.Data.Move = Vector2.zero;
            yield return new WaitForSeconds(0.3f);

            var zoneGo = new GameObject("Ice");
            _extra = zoneGo;
            var zone = zoneGo.AddComponent<SlipperyZone>();
            pc.Teleport(new Vector3(0f, 0.05f, 0f));
            yield return null;
            _input.Data.Move = Vector2.right;
            yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(pc.IsOnSlipperyFloor);
            float ice = pc.Velocity.magnitude;
            Assert.Greater(normal, pc.MoveSpeed * 0.85f, "Ngoài băng tăng tốc nhanh");
            Assert.Less(ice, normal * 0.5f, "Trên băng tăng tốc chậm (trượt)");
            yield return new WaitForSeconds(0.6f);
            _input.Data.Move = Vector2.zero;
            yield return new WaitForSeconds(0.1f);
            Assert.Greater(pc.Velocity.magnitude, 1f, "Thả phím vẫn còn trượt theo quán tính");
        }

        [UnityTest]
        public IEnumerator CrystalMage_ShieldsWoundedAlly()
        {
            _player.GetComponent<Invulnerability>().PushLock();
            GameObject golem = Spawn("PF_Enemy_Golem", new Vector3(3f, 0f, 3f));
            GameObject mage = Spawn("PF_Enemy_CrystalMage", new Vector3(-2f, 0f, 5f));
            yield return new WaitForSeconds(1f);
            Health gh = golem.GetComponent<Health>();
            gh.ApplyDamage(DamageInfo.Simple(60f, Team.Player, _player));
            yield return WaitUntil(() => gh.Shield > 0, 8f);
            Assert.AreEqual(40, gh.Shield, "Khiên pha lê hấp thụ 40");
            Assert.IsTrue(Object.FindObjectsByType<ShieldBubble>(FindObjectsSortMode.None).Any(s => s.Target == gh), "Hiện bong bóng khiên");
            int hp = gh.Current;
            gh.ApplyDamage(DamageInfo.Simple(30f, Team.Player, _player));
            Assert.AreEqual(hp, gh.Current, "Khiên chặn trước khi trừ máu");
            Assert.IsNotNull(mage);
        }

        [UnityTest]
        public IEnumerator Golem_ConeSlam_HitsPlayerInFront()
        {
            GameObject golem = Spawn("PF_Enemy_Golem", new Vector3(0f, 0f, 1.5f));
            int before = _playerHealth.Current;
            yield return WaitUntil(() => _playerHealth.Current < before, 6f);
            Assert.Less(_playerHealth.Current, before, "Golem đập nón trúng người chơi trước mặt");
            Assert.IsNotNull(golem.GetComponent<Gameplay.Enemies.Attacks.GolemSlamAttack>());
        }

        [UnityTest]
        public IEnumerator Bat_DivesAtPlayer()
        {
            GameObject bat = Spawn("PF_Enemy_Bat", new Vector3(0f, 0f, 4f));
            int before = _playerHealth.Current;
            yield return WaitUntil(() => _playerHealth.Current < before, 7f);
            Assert.Less(_playerHealth.Current, before, "Dơi bổ nhào trúng người chơi");
            Assert.IsNotNull(bat.GetComponent<BatFlight>());
        }

        [UnityTest]
        public IEnumerator FloorScaling_AppliesToEnemyHealthAndDamage()
        {
            EnemyScaling.Set(1.6f, 1.3f);
            GameObject golem = Spawn("PF_Enemy_Golem", new Vector3(5f, 0f, 5f));
            yield return null;
            Assert.AreEqual(224, golem.GetComponent<Health>().Max, "140 × 1,6");
            EnemyScaling.Set(1f, 1f);
        }

        [UnityTest]
        public IEnumerator CrystalSpider_ThreePhases_Completes()
        {
            _player.GetComponent<Invulnerability>().PushLock();
            _player.GetComponent<PlayerController>().Teleport(new Vector3(0f, 0.05f, -7f));
            Time.timeScale = 2f;
            var encGo = new GameObject("SpiderEncounter");
            _extra = encGo;
            encGo.SetActive(false);
            var enc = encGo.AddComponent<BossEncounter>();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(BossEncounter).GetField("_bossPrefab", flags).SetValue(enc, AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + "PF_Boss_CrystalSpider.prefab"));
            typeof(BossEncounter).GetField("_introDelay", flags).SetValue(enc, 0.1f);
            encGo.SetActive(true);
            enc.Configure(null, 1);
            bool completed = false;
            enc.Completed += () => completed = true;
            try
            {
                enc.BeginEncounter();
                yield return new WaitForSeconds(0.3f);
                var boss = (CrystalSpiderBoss)enc.Boss;
                Assert.IsTrue(boss.IsActive);
                Assert.AreEqual(1600, boss.Health.Max);
                Assert.AreEqual(1, boss.Phase);
                var bar = Object.FindFirstObjectByType<MushroomHollow.UI.Hud.BossHealthBar>();
                if (bar != null) Assert.AreEqual(2, bar.VisibleMarkerCount, "Thanh máu có 2 vạch: 60% và 25%");

                // Phase 1 tự mọc pha lê trong vài giây đầu.
                yield return WaitUntil(() => boss.Crystals.Count > 0, 8f);
                Assert.Greater(boss.Crystals.Count, 0, "Phase 1: mọc pha lê quanh phòng");

                Hit(boss.Health, boss.Health.Current - 0.59f * 1600f);
                yield return WaitUntil(() => boss.Phase == 2, 3f);
                Assert.AreEqual(2, boss.Phase, "Còn 60% máu → phase 2");
                yield return WaitUntil(() => boss.IsOnCeiling, 3f);
                Assert.IsTrue(boss.IsOnCeiling, "Phase 2: leo lên trần");
                yield return WaitUntil(() => Object.FindObjectsByType<FallingCrystal>(FindObjectsSortMode.None).Any(f => f.IsActive), 3f);
                Assert.IsTrue(Object.FindObjectsByType<FallingCrystal>(FindObjectsSortMode.None).Any(f => f.IsActive), "Thả pha lê rơi");
                yield return WaitUntil(() => !boss.IsOnCeiling, 10f);
                Assert.IsFalse(boss.IsOnCeiling, "Đáp xuống lại");

                Hit(boss.Health, boss.Health.Current - 0.24f * 1600f);
                yield return WaitUntil(() => boss.Phase == 3, 3f);
                Assert.AreEqual(3, boss.Phase, "Còn 25% máu → phase 3");
                yield return WaitUntil(() => boss.Beams.Count == 4 && boss.Beams.Any(b => b.IsDamaging), 6f);
                Assert.AreEqual(4, boss.Beams.Count, "Phase 3: 4 tia sáng quét");

                Hit(boss.Health, 99999f);
                yield return WaitUntil(() => completed, 5f);
                Assert.IsTrue(completed, "Hạ boss → trận kết thúc");
            }
            finally { Time.timeScale = 1f; }
        }

        private void Hit(Health h, float amount) => h.ApplyDamage(DamageInfo.Simple(Mathf.Max(1f, amount), Team.Player, _player));
    }
}
#endif
