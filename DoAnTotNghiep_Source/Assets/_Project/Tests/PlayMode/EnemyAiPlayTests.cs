#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>
    /// Kiểm tra AI quái trên prefab thật với NavMesh nướng lúc chạy:
    /// Slime Mốc đuổi và cắn người chơi, Nấm Phun bắn trúng, Slime tách đôi, phòng 2 đợt quái được dọn sạch.
    /// </summary>
    public class EnemyAiPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string DefDir = "Assets/_Project/Data/Enemies/";

        private sealed class IdleInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private sealed class ListGroup : IEnemyGroup
        {
            public readonly List<EnemyBrain> Members = new();
            public void Register(EnemyBrain enemy) { enemy.Group = this; Members.Add(enemy); }
        }

        private GameObject _ground, _player;
        private Health _playerHealth;
        private readonly List<GameObject> _extra = new();

        private static EnemyDefinition Def(string file) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefDir + file + ".asset");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            AttackTokens.Clear();
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.name = "TestGround";
            _ground.layer = PhysicsLayers.Environment;
            _ground.transform.localScale = new Vector3(30f, 1f, 30f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            var surface = _ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; // chính object này
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();

            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            var input = _player.AddComponent<IdleInput>();
            input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(input);
            _playerHealth = _player.GetComponent<Health>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PoolService.ClearAll();
            foreach (GameObject go in _extra) if (go != null) Object.Destroy(go);
            _extra.Clear();
            Object.Destroy(_player);
            Object.Destroy(_ground);
            Time.timeScale = 1f;
            AttackTokens.Clear();
            yield return null;
        }

        private EnemyBrain SpawnEnemy(string defFile, Vector3 position)
        {
            EnemyDefinition def = Def(defFile);
            Assert.IsNotNull(def, defFile);
            Assert.IsNotNull(def.Prefab, defFile + " chưa có prefab");
            GameObject go = PoolService.Spawn(def.Prefab, position, Quaternion.LookRotation(-position.normalized));
            return go.GetComponent<EnemyBrain>();
        }

        private static IEnumerator WaitUntilOrTimeout(System.Func<bool> condition, float seconds)
        {
            float until = Time.time + seconds;
            while (!condition() && Time.time < until) yield return null;
        }

        [UnityTest]
        public IEnumerator SlimeMold_ChasesAndLeapsOntoPlayer()
        {
            EnemyBrain slime = SpawnEnemy("ENM_SlimeMold", new Vector3(0f, 0f, 7f));
            var seen = new HashSet<string>();
            float until = Time.time + 8f;
            while (Time.time < until && _playerHealth.Current == _playerHealth.Max)
            {
                seen.Add(slime.StateName);
                yield return null;
            }
            Assert.Less(_playerHealth.Current, _playerHealth.Max, "Slime phải cắn trúng người chơi. Trạng thái đã qua: " + string.Join(",", seen));
            Assert.IsTrue(seen.Contains("Spawn") && seen.Contains("Chase") && seen.Contains("Attack"), string.Join(",", seen));
        }

        [UnityTest]
        public IEnumerator SporeShooter_HitsPlayerFromRange()
        {
            EnemyBrain spore = SpawnEnemy("ENM_SporeShooter", new Vector3(0f, 0f, 8f));
            yield return WaitUntilOrTimeout(() => _playerHealth.Current < _playerHealth.Max, 8f);
            Assert.Less(_playerHealth.Current, _playerHealth.Max, "Nấm Phun phải bắn trúng. Trạng thái: " + spore.StateName);
            Vector3 d = spore.transform.position - _player.transform.position;
            d.y = 0f;
            Assert.Greater(d.magnitude, 3f, "Nấm Phun phải đứng xa mà bắn");
        }

        [UnityTest]
        public IEnumerator SlimeMold_SplitsIntoTwoOnDeath()
        {
            var group = new ListGroup();
            EnemyBrain slime = SpawnEnemy("ENM_SlimeMold", new Vector3(0f, 0f, 9f));
            group.Register(slime);
            yield return new WaitForSeconds(1f);

            slime.Health.ApplyDamage(DamageInfo.Simple(9999f, Team.Player, _player));
            yield return null;
            Assert.AreEqual(3, group.Members.Count, "Phải có 2 slime con được đăng ký vào nhóm");
            EnemyBrain a = group.Members[1], b = group.Members[2];
            Assert.IsFalse(a.Health.IsDead || b.Health.IsDead);
            Assert.AreEqual(Def("ENM_SlimeMold_Small").MaxHealth, a.Health.Max);
            Assert.AreEqual("Dead", slime.StateName);

            yield return new WaitForSeconds(1f);
            Assert.IsFalse(slime.gameObject.activeSelf, "Slime mẹ phải được trả về pool");
            Assert.IsTrue(a.gameObject.activeSelf && b.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator EnemyDies_FromAnyState_AndReturnsToPool()
        {
            EnemyBrain slime = SpawnEnemy("ENM_SlimeMold_Small", new Vector3(0f, 0f, 5f));
            yield return WaitUntilOrTimeout(() => slime.StateName == "Attack" || slime.StateName == "Cooldown", 6f);
            slime.Health.ApplyDamage(DamageInfo.Simple(9999f, Team.Player));
            Assert.AreEqual("Dead", slime.StateName, "Chết phải vào trạng thái Dead ngay trong khung hình");
            Assert.AreEqual(0, AttackTokens.CountFor(_playerHealth), "Chết phải trả vé tấn công");
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(slime.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Stun_StopsEnemy_ThenImmunity()
        {
            EnemyBrain slime = SpawnEnemy("ENM_SlimeMold", new Vector3(0f, 0f, 7f));
            yield return new WaitForSeconds(1.2f);
            Assert.IsTrue(slime.ApplyStun(0.5f));
            Assert.AreEqual("Stunned", slime.StateName);
            yield return new WaitForSeconds(0.7f);
            Assert.AreNotEqual("Stunned", slime.StateName);
            Assert.IsFalse(slime.ApplyStun(0.5f), "Vừa hết choáng thì được miễn choáng 2 s");
        }

        [UnityTest]
        public IEnumerator WaveSpawner_TwoWaves_ClearsRoom()
        {
            // Người chơi bất tử để test chỉ đo luồng đợt quái.
            _player.GetComponent<Invulnerability>().PushLock();

            var roomGo = new GameObject("TestRoom");
            roomGo.SetActive(false);
            _extra.Add(roomGo);
            var points = new Transform[4];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new GameObject("SP" + i).transform;
                points[i].SetParent(roomGo.transform, false);
                points[i].localPosition = Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 6f;
            }
            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.transform.SetParent(roomGo.transform, false);
            door.transform.localPosition = new Vector3(0f, 1f, -12f);

            var spawner = roomGo.AddComponent<WaveSpawner>();
            var waves = new List<Wave>
            {
                new() { DelayBefore = 0.2f, Entries = { new WaveEntry { Enemy = Def("ENM_SlimeMold_Small"), Count = 2 } } },
                new() { DelayBefore = 0.2f, Entries = { new WaveEntry { Enemy = Def("ENM_SporeShooter"), Count = 1 },
                                                        new WaveEntry { Enemy = Def("ENM_SlimeMold"), Count = 1 } } },
            };
            SetField(spawner, "_waves", waves);
            SetField(spawner, "_spawnPoints", points);
            SetField(spawner, "_doors", new[] { door });
            SetField(spawner, "_debugOverlay", false);
            roomGo.SetActive(true);
            yield return null;

            Assert.AreEqual(RoomCombatState.Running, spawner.State, "Người chơi đứng trong phòng thì trận phải bắt đầu");
            Assert.IsTrue(door.activeSelf, "Cửa phải đóng");

            int wavesSeen = 0;
            spawner.WaveStarted += _ => wavesSeen++;
            float until = Time.time + 20f;
            while (spawner.State != RoomCombatState.Cleared && Time.time < until)
            {
                // "Người chơi" hạ mọi quái đã xuất hiện xong.
                foreach (EnemyBrain e in spawner.Alive.ToArray())
                    if (!e.IsSpawning && !e.Health.IsDead) e.Health.ApplyDamage(DamageInfo.Simple(9999f, Team.Player));
                yield return new WaitForSeconds(0.1f);
            }
            Assert.AreEqual(RoomCombatState.Cleared, spawner.State);
            Assert.AreEqual(2, wavesSeen);
            Assert.IsFalse(door.activeSelf, "Dọn sạch thì cửa phải mở");
            _player.GetComponent<Invulnerability>().PopLock();
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
