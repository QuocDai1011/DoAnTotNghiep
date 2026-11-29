#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Village;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T18 – luật co-op chạy được không cần mạng (nhóm giả lập): Gục / cứu / hồn ma, độ khó theo số người, luật cửa, đạn chỉ để nhìn.</summary>
    public class CoopRulesPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";

        private sealed class FakeParty : IPartySession
        {
            public bool InParty { get; set; } = true;
            public string GatePrompt => "";
            public bool CanEnter => false;
            public void RequestEnter() { }
        }

        private sealed class TestInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private IPartySession _savedParty;
        private float _savedDowned;
        private GameObject _ground, _player;
        private Health _ph;
        private TestInput _input;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savedParty = PartySession.Current;
            _savedDowned = CoopLife.DownedDuration;
            MetaProgress.UseStore(new MemoryMetaStore());
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.layer = PhysicsLayers.Environment;
            _ground.transform.localScale = new Vector3(30f, 1f, 30f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            var surface = _ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();
            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _input = _player.AddComponent<TestInput>();
            _input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(_input);
            _ph = _player.GetComponent<Health>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PartySession.Current = _savedParty;
            CoopLife.DownedDuration = _savedDowned;
            EnemyScaling.PartySize = 1;
            PoolService.ClearAll();
            if (_player != null) Object.Destroy(_player);
            if (_ground != null) Object.Destroy(_ground);
            yield return null;
        }

        private static DamageInfo Lethal()
        {
            var d = DamageInfo.Simple(99999f, Team.Neutral);
            d.Flags = DamageFlags.IgnoreInvulnerability | DamageFlags.IgnoreArmor;
            return d;
        }

        [UnityTest]
        public IEnumerator Party_Death_IsDowned_ThenGhost_ThenRevivesWhenRoomCleared()
        {
            PartySession.Current = new FakeParty();
            CoopLife.DownedDuration = 0.5f;
            var life = _player.GetComponent<CoopLife>();
            Assert.IsNotNull(life, "PF_Player_Base có CoopLife (menu Network → Build T18)");
            _ph.ApplyDamage(Lethal());
            Assert.IsTrue(_ph.IsDead);
            Assert.AreEqual(LifeState.Downed, life.State, "co-op: hết máu là Gục, chưa thua");
            Assert.IsFalse(CombatRegistry.Players.Any(p => p == _ph && !p.IsDead), "quái bỏ qua người đang gục (đã 'chết')");

            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(LifeState.Ghost, life.State, "hết giờ chờ cứu → hồn ma");
            var pc = _player.GetComponent<PlayerController>();
            Assert.IsTrue(pc.GhostMode);
            _input.Data.Move = Vector2.right;
            _input.Data.Held = _input.Data.Pressed = PlayerButtons.Attack | PlayerButtons.Dash;
            Assert.AreEqual(Vector2.right, pc.CurrentInput.Move, "hồn ma đi lại được");
            Assert.AreEqual(PlayerButtons.None, pc.CurrentInput.Held, "hồn ma không đánh / lướt");
            Vector3 before = _player.transform.position;
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(_player.transform.position.x - before.x, 0.3f);

            EventBus.Publish(new RoomCleared(null));
            Assert.AreEqual(LifeState.Alive, life.State, "đội dọn xong phòng → hồn ma hồi sinh");
            Assert.IsFalse(_ph.IsDead);
            Assert.AreEqual(Mathf.RoundToInt(_ph.Max * CoopLife.ReviveHealth), _ph.Current);
            Assert.IsFalse(pc.GhostMode);
        }

        [UnityTest]
        public IEnumerator Party_Downed_RescuedBackTo30Percent()
        {
            PartySession.Current = new FakeParty();
            var life = _player.GetComponent<CoopLife>();
            _ph.ApplyDamage(Lethal());
            Assert.AreEqual(LifeState.Downed, life.State);
            life.Revive();
            yield return null;
            Assert.AreEqual(LifeState.Alive, life.State);
            Assert.AreEqual(Mathf.RoundToInt(_ph.Max * CoopLife.ReviveHealth), _ph.Current);
        }

        [Test]
        public void Solo_Death_IsNotDowned()
        {
            PartySession.Current = null;
            var life = _player.GetComponent<CoopLife>();
            _ph.ApplyDamage(Lethal());
            Assert.AreEqual(LifeState.Alive, life.State, "chơi đơn: chết là thua như cũ, không có Gục");
        }

        [UnityTest]
        public IEnumerator PartySize_ScalesHealth_AndAddsEnemiesPerWave()
        {
            Assert.AreEqual(1.7f, EnemyScaling.PartyHealthFactor(2));
            Assert.AreEqual(2.9f, EnemyScaling.PartyHealthFactor(4));
            EnemyScaling.PartySize = 3;
            Assert.AreEqual(Mathf.RoundToInt(100 * EnemyScaling.HealthMultiplier * 2.3f), EnemyScaling.ScaleHealth(100));

            var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/ENM_SlimeMold.asset");
            var go = new GameObject("Room");
            go.transform.position = new Vector3(0f, 0f, 8f);
            var spawner = go.AddComponent<WaveSpawner>();
            var wave = new Wave { DelayBefore = 0f };
            wave.Entries.Add(new WaveEntry { Enemy = def, Count = 1 });
            spawner.Configure(new System.Collections.Generic.List<Wave> { wave }, 1, new Transform[0], null, new Vector3(6f, 4f, 6f));
            spawner.Begin();
            yield return null;
            yield return null;
            Assert.AreEqual(3, spawner.AliveCount, "3 người: đợt 1 quái thành 3 quái (+1 mỗi người)");
            Assert.AreEqual(EnemyScaling.ScaleHealth(def.MaxHealth), spawner.Alive[0].Health.Max);
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator CosmeticProjectile_FliesButNeverHits_AndIsNotReBroadcast()
        {
            var arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/FX/PF_Projectile_Arrow.prefab")
                              ?? Gameplay.GameDatabase.Instance.NetProjectiles.First(p => p.name.Contains("Arrow"));
            var dummyDef = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/ENM_SlimeMold.asset");
            EnemyBrain target = PoolService.Spawn(dummyDef.Prefab, new Vector3(0f, 0f, 4f), Quaternion.identity).GetComponent<EnemyBrain>();
            yield return null;
            int hp = target.Health.Current;
            int launched = 0;
            void OnLaunched(Projectile p, Vector3 o, Vector3 d, Projectile.LaunchSettings s) => launched++;
            Projectile.Launched += OnLaunched;
            try
            {
                Projectile arrow = PoolService.Spawn(arrowPrefab, new Vector3(0f, 0.8f, 1f), Quaternion.identity).GetComponent<Projectile>();
                arrow.LaunchCosmetic(new Vector3(0f, 0.8f, 1f), Vector3.forward, new Projectile.LaunchSettings { Speed = 25f, Range = 12f, Radius = 0.4f });
                Assert.IsTrue(arrow.IsCosmetic);
                yield return new WaitForSeconds(0.8f);
                Assert.AreEqual(hp, target.Health.Current, "đạn dựng lại từ máy khác không gây sát thương");
                Assert.AreEqual(0, launched, "đạn dựng lại không được gửi đi lần nữa");
            }
            finally { Projectile.Launched -= OnLaunched; }
        }

        [UnityTest]
        public IEnumerator Party_DoorsToUnvisitedRoomsBlocked_VoteAtDoor_PartyMoveTeleports()
        {
            Object.Destroy(_player); // dùng nhân vật của scene Dungeon
            Object.Destroy(_ground);
            PartySession.Current = new FakeParty();
            MetaProgress.SelectedClassId = "class.swordsman"; // không mở bảng chọn lớp (khóa input) khi vào hầm
            SceneManager.LoadScene("Dungeon");
            float end = Time.realtimeSinceStartup + 20f;
            FloorManager floor = null;
            while ((floor == null || floor.Rooms == null || floor.Rooms.Count == 0) && Time.realtimeSinceStartup < end)
            {
                floor = Object.FindAnyObjectByType<FloorManager>();
                yield return null;
            }
            Assert.IsNotNull(floor);
            yield return null;
            yield return null;
            RoomManager rm = floor.RoomManager;
            RoomInstance start = rm.Current;
            Assert.IsNotNull(start);
            Assert.IsTrue(start.IsVisited);

            DoorSocket door = start.Sockets.First(s => s.IsUsed && start.NeighborAt(s.Direction) != null);
            RoomInstance next = start.NeighborAt(door.Direction);
            Assert.IsFalse(next.IsVisited);
            Assert.IsTrue(door.Gate.activeSelf, "co-op: cửa sang phòng chưa ai vào bị chặn");

            Health me = CombatRegistry.LocalPlayer;
            me.GetComponent<PlayerController>().Teleport(door.Doorway + (start.transform.position - door.Doorway).normalized * 1f);
            yield return null;
            yield return null;
            Assert.AreEqual(PartyVote.DoorCode(start.Node.Id, door.Direction), PartyVote.Current, "đứng ở cửa = bỏ phiếu đi qua cửa đó");

            Assert.IsTrue(rm.PartyMove(start.Node.Id, door.Direction));
            yield return null;
            yield return null;
            Assert.IsTrue(next.Contains(me.transform.position), "cả đội được kéo sang phòng bên kia");
            Assert.IsTrue(next.IsVisited);
            Assert.AreSame(next, rm.Current);
            Assert.IsFalse(door.Gate.activeSelf, "phòng đã có người vào: cửa mở lại");

            PartySession.Current = null;
            yield return null;
            var empty = SceneManager.CreateScene("CoopRulesEmpty");
            Scene old = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(empty);
            AsyncOperation unload = SceneManager.UnloadSceneAsync(old);
            while (unload != null && !unload.isDone) yield return null;
            GameManager.Instance?.MarkStateWithoutLoad(GameState.Boot);
        }
    }
}
#endif
