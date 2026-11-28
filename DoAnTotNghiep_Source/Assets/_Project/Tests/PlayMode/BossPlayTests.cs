#if UNITY_EDITOR
using System.Collections;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.UI.Hud;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T9: Bọ Cánh Cứng (giáp trước), Vua Slime Mốc 2 phase (30%, bất tử 0,5 s, 3 slime dùng chung máu, nhập lại).</summary>
    public class BossPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string BossPrefab = "Assets/_Project/Prefabs/Enemies/PF_Boss_SlimeKing.prefab";
        private const string BeetlePrefab = "Assets/_Project/Prefabs/Enemies/PF_Enemy_Beetle.prefab";

        private sealed class IdleInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private GameObject _ground, _player, _encounterGo;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            AttackTokens.Clear();
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.layer = PhysicsLayers.Environment;
            _ground.transform.localScale = new Vector3(30f, 1f, 30f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            var surface = _ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();

            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, -8f), Quaternion.identity);
            var input = _player.AddComponent<IdleInput>();
            input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(input);
            _player.GetComponent<Invulnerability>().PushLock(); // test đo luồng boss, không để người chơi chết
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_encounterGo != null) Object.Destroy(_encounterGo);
            Object.Destroy(_player);
            Object.Destroy(_ground);
            PoolService.ClearAll();
            yield return null;
        }

        private BossEncounter MakeEncounter()
        {
            _encounterGo = new GameObject("TestEncounter");
            _encounterGo.SetActive(false);
            var enc = _encounterGo.AddComponent<BossEncounter>();
            typeof(BossEncounter).GetField("_bossPrefab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(enc, AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab));
            typeof(BossEncounter).GetField("_introDelay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(enc, 0.1f);
            _encounterGo.SetActive(true);
            enc.Configure(null, 1);
            return enc;
        }

        private static void Hit(Health h, float amount, GameObject source) =>
            h.ApplyDamage(DamageInfo.Simple(amount, Team.Player, source));

        [UnityTest]
        public IEnumerator SlimeKing_FullFight_TwoPhases_SharedHealth_Completes()
        {
            BossEncounter enc = MakeEncounter();
            bool completed = false;
            enc.Completed += () => completed = true;
            enc.BeginEncounter();
            yield return new WaitForSeconds(0.3f);
            var boss = (SlimeKingBoss)enc.Boss;
            Assert.IsTrue(boss.IsActive, "Boss phải xuất hiện sau đoạn mở màn");
            Assert.AreEqual(900, boss.Health.Max);
            Assert.AreEqual(1, boss.Phase);

            var bar = Object.FindFirstObjectByType<BossHealthBar>();
            Assert.IsNotNull(bar);
            Assert.IsTrue(bar.IsVisible, "Thanh máu boss phải hiện");

            // Xuống 30% → bất tử 0,5 s → phase 2.
            Hit(boss.Health, 640f, _player);
            yield return null;
            yield return null;
            int hp = boss.Health.Current;
            Hit(boss.Health, 50f, _player);
            Assert.AreEqual(hp, boss.Health.Current, "Bất tử 0,5 s lúc đổi phase");
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(2, boss.Phase);
            Assert.AreEqual(3, boss.Fragments.Count, "Tách thành 3 slime");

            // Slime con dùng chung thanh máu và đang miễn sát thương.
            Hurtbox fragHurtbox = boss.Fragments[0].Hurtbox;
            Assert.AreSame(boss.Health, fragHurtbox.Health, "Slime con trỏ về máu boss");
            hp = boss.Health.Current;
            DamageResult immune = fragHurtbox.ReceiveHit(DamageInfo.Simple(40f, Team.Player, _player));
            Assert.IsTrue(immune.Blocked, "Lúc tách: bất tử");
            Assert.AreEqual(hp, boss.Health.Current);

            // Chờ nhập lại (8 s) → bị thương được.
            float until = Time.time + 12f;
            while (!boss.Merged && Time.time < until) yield return null;
            Assert.IsTrue(boss.Merged, "Sau 8 s phải nhập lại giữa phòng");
            Hit(boss.Health, 40f, _player);
            Assert.Less(boss.Health.Current, hp, "Lúc nhập lại: bị thương");

            Hit(boss.Health, 9999f, _player);
            Assert.IsTrue(boss.Health.IsDead);
            Assert.AreEqual(0, boss.Fragments.Count);
            yield return new WaitForSeconds(1.8f);
            Assert.IsTrue(completed, "Boss chết → trận kết thúc, phòng được dọn");
            Assert.IsFalse(bar.IsVisible, "Ẩn thanh máu boss");
        }

        [UnityTest]
        public IEnumerator SlimeKing_SlamDamagesPlayer()
        {
            _player.GetComponent<Invulnerability>().PopLock();
            _player.GetComponent<PlayerController>().Teleport(new Vector3(0f, 0.05f, -2f));
            var health = _player.GetComponent<Health>();
            BossEncounter enc = MakeEncounter();
            enc.BeginEncounter();
            float until = Time.time + 8f;
            while (health.Current == health.Max && Time.time < until) yield return null;
            Assert.Less(health.Current, health.Max, "Boss phải gây sát thương (nhảy đập / giọt nhớt)");
        }

        [UnityTest]
        public IEnumerator Beetle_FrontArmorBlocks80_BackTakesFull()
        {
            var beetle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BeetlePrefab), new Vector3(0f, 0f, 4f), Quaternion.LookRotation(Vector3.back));
            yield return null;
            var h = beetle.GetComponent<Health>();
            Assert.AreEqual(90, h.Max);

            var front = DamageInfo.Simple(50f, Team.Player, _player);
            front.Direction = Vector3.forward; // từ người chơi (z âm) đánh vào mặt bọ (đang nhìn về z âm)
            int before = h.Current;
            h.ApplyDamage(front);
            Assert.AreEqual(10, before - h.Current, "Phía trước: giảm 80% (50 → 10)");

            var back = DamageInfo.Simple(50f, Team.Player, _player);
            back.Direction = Vector3.back; // đánh từ sau lưng
            before = h.Current;
            h.ApplyDamage(back);
            Assert.AreEqual(50, before - h.Current, "Sau lưng: nhận đủ");
            Object.Destroy(beetle);
        }

        [UnityTest]
        public IEnumerator Beetle_ChargesAndHitsPlayer()
        {
            _player.GetComponent<Invulnerability>().PopLock();
            var health = _player.GetComponent<Health>();
            var beetle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BeetlePrefab), new Vector3(0f, 0f, -2f), Quaternion.LookRotation(Vector3.back));
            float until = Time.time + 8f;
            var brain = beetle.GetComponent<EnemyBrain>();
            bool sawAttack = false;
            while (health.Current == health.Max && Time.time < until)
            {
                sawAttack |= brain.StateName == "Attack";
                yield return null;
            }
            Assert.IsTrue(sawAttack, "Bọ phải vào trạng thái Tấn công (húc)");
            Assert.Less(health.Current, health.Max, "Cú húc phải trúng");
            Object.Destroy(beetle);
        }
    }
}
#endif
