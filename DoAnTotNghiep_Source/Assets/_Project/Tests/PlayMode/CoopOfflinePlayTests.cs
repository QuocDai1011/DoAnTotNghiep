#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Network;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>
    /// T17 – các khối co-op chạy được không cần mạng: quái con rối, phòng con rối, cổng mạng (NetGate) giả lập máy khách,
    /// nhân vật cục bộ / bản sao, cue hoạt ảnh, bảng loại quái, chơi đơn qua GameMode.Single.
    /// </summary>
    public class CoopOfflinePlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string DefDir = "Assets/_Project/Data/Enemies/";

        private sealed class IdleInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        /// <summary>Giả lập máy khách: không mô phỏng quái, đòn của quái lên nhân vật cục bộ bị chặn.</summary>
        private sealed class ClientGate : INetGate
        {
            public bool IsAuthority => false;
            public int Blocked;

            public bool InterceptDamage(Health target, in DamageInfo info, out DamageResult result)
            {
                result = default;
                if (target.Team == Team.Player && info.SourceTeam == Team.Enemy) { Blocked++; result.Blocked = true; return true; }
                return false;
            }

            public bool InterceptStatus(StatusEffectHandler target, StatusType type, float duration, GameObject source, float magnitude) => false;
        }

        private GameObject _ground, _player;
        private Health _ph;
        private INetGate _savedGate;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savedGate = NetGate.Current;
            NetGate.Current = null;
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
            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            var input = _player.AddComponent<IdleInput>();
            input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(input);
            _ph = _player.GetComponent<Health>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            NetGate.Current = _savedGate;
            PoolService.ClearAll();
            Object.Destroy(_player);
            Object.Destroy(_ground);
            AttackTokens.Clear();
            yield return null;
        }

        private static EnemyBrain Spawn(string def, Vector3 pos)
        {
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefDir + def + ".asset");
            return PoolService.Spawn(d.Prefab, pos, Quaternion.identity).GetComponent<EnemyBrain>();
        }

        [UnityTest]
        public IEnumerator PuppetEnemy_HasNoAi_ReplaysAttackHarmlessly_ThenResumesAiOnTakeover()
        {
            var gate = new ClientGate();
            NetGate.Current = gate;
            EnemyBrain slime = Spawn("ENM_SlimeMold", new Vector3(0f, 0f, 3.5f));
            slime.SetPuppet(true);
            Assert.IsTrue(slime.IsPuppet);
            Assert.IsFalse(slime.Agent.enabled, "con rối tắt NavMeshAgent (vị trí do ảnh chụp đặt)");
            Vector3 start = slime.transform.position;
            yield return new WaitForSeconds(2f);
            Assert.Less(Vector3.Distance(start, slime.transform.position), 0.05f, "con rối không tự đuổi theo");
            Assert.AreEqual(_ph.Max, _ph.Current);

            slime.PuppetAttack(_ph);
            Assert.IsTrue(slime.Attack.IsRunning, "con rối diễn lại đòn (báo trước) Master vừa ra");
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(_ph.Max, _ph.Current, "đòn của con rối không gây sát thương: Master mới quyết định");

            // Master thoát → máy này tiếp quản: AI chạy, quái cắn trúng.
            NetGate.Current = null;
            slime.SetPuppet(false);
            Assert.IsTrue(slime.Agent.enabled);
            float until = Time.time + 8f;
            while (_ph.Current == _ph.Max && Time.time < until) yield return null;
            Assert.Less(_ph.Current, _ph.Max, "tiếp quản xong AI hoạt động lại");
        }

        [UnityTest]
        public IEnumerator PuppetSlime_DoesNotSplitLocally_PredictedHitNeverKills_NetworkKillDies()
        {
            NetGate.Current = new ClientGate();
            EnemyBrain slime = Spawn("ENM_SlimeMold", new Vector3(0f, 0f, 6f));
            slime.SetPuppet(true);
            int before = CombatRegistry.Enemies.Count;
            DamageResult r = slime.Health.ApplyPredicted(DamageInfo.Simple(9999f, Team.Player, _player));
            Assert.IsFalse(r.Killed);
            Assert.IsFalse(slime.Health.IsDead);
            Assert.AreEqual(1, slime.Health.Current, "dự đoán giữ tối thiểu 1 máu");
            Assert.Greater(r.Amount, 0, "vẫn báo số sát thương để hiện số / hút máu");

            GameObject killer = null;
            void OnDied(HealthDied e) { if (e.Target == slime.Health) killer = e.Killer; }
            EventBus.Subscribe<HealthDied>(OnDied);
            slime.Health.NetworkKill(_player);
            EventBus.Unsubscribe<HealthDied>(OnDied);
            Assert.IsTrue(slime.Health.IsDead);
            Assert.AreSame(_player, killer, "người hạ gục theo Master (tính nhiệm vụ, vật phẩm khi hạ quái)");
            yield return null;
            Assert.LessOrEqual(CombatRegistry.Enemies.Count, before, "máy khách không tự sinh slime con – Master sinh, ảnh chụp gửi về");
        }

        [UnityTest]
        public IEnumerator PuppetRoom_FollowsMasterState_DoorsWavesCleared()
        {
            var go = new GameObject("Room");
            var door = new GameObject("Door");
            var spawner = go.AddComponent<WaveSpawner>();
            var waves = new List<Wave> { new(), new() };
            spawner.Configure(waves, 1, new Transform[0], new[] { door }, new Vector3(10f, 4f, 10f));
            spawner.IsPuppet = true;
            int waveEvents = 0, cleared = 0;
            spawner.WaveStarted += _ => waveEvents++;
            spawner.Cleared += () => cleared++;
            _player.transform.position = go.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(RoomCombatState.Idle, spawner.State, "phòng con rối không tự bắt đầu khi người chơi bước vào");

            spawner.PuppetSync(RoomCombatState.Running, 0);
            Assert.AreEqual(RoomCombatState.Running, spawner.State);
            Assert.IsTrue(door.activeSelf, "khóa cửa theo Master");
            spawner.PuppetSync(RoomCombatState.Running, 1);
            Assert.AreEqual(2, waveEvents);
            spawner.PuppetSync(RoomCombatState.Cleared, 1);
            Assert.AreEqual(RoomCombatState.Cleared, spawner.State);
            Assert.IsFalse(door.activeSelf);
            Assert.AreEqual(1, cleared);
            Object.Destroy(go);
            Object.Destroy(door);
        }

        [UnityTest]
        public IEnumerator LocalPlayer_SkipsProxies_ProxyDamageCanBeRouted()
        {
            var proxyGo = new GameObject("Proxy");
            proxyGo.SetActive(false);
            var proxy = proxyGo.AddComponent<Health>();
            proxy.Team = Team.Player;
            proxy.IsProxy = true;
            proxyGo.SetActive(true);
            yield return null;
            Assert.AreSame(_ph, CombatRegistry.LocalPlayer, "HUD/camera/nhặt đồ dùng nhân vật của máy này");
            Assert.Contains(proxy, (System.Collections.ICollection)CombatRegistry.Players, "quái vẫn nhắm được bản sao");

            NetGate.Current = new ClientGate();
            DamageResult r = _ph.ApplyDamage(DamageInfo.Simple(10f, Team.Enemy));
            Assert.IsTrue(r.Blocked, "máy khách: đòn quái lên nhân vật mình do Master quyết định");
            r = _ph.ApplyDamage(DamageInfo.Simple(10f, Team.Neutral));
            Assert.IsFalse(r.Blocked, "bẫy/môi trường vẫn tính tại chỗ");
            NetGate.Current = null;
            Object.Destroy(proxyGo);
        }

        [Test]
        public void AnimatorCue_PlayActionAndBlock_RaiseCues_ReplayOnOtherAnimator()
        {
            var anim = _player.GetComponent<CharacterAnimator>();
            var cues = new List<AnimCueKind>();
            anim.Cue += (k, a, d) => cues.Add(k);
            anim.PlayAction("Cast", 0.4f);
            anim.SetBlocking(true);
            anim.SetBlocking(false);
            CollectionAssert.AreEqual(new[] { AnimCueKind.Action, AnimCueKind.BlockOn, AnimCueKind.BlockOff, AnimCueKind.Locomotion }, cues);

            var other = new GameObject("ProxyAnim").AddComponent<CharacterAnimator>();
            Assert.DoesNotThrow(() =>
            {
                other.ApplyCue(AnimCueKind.Swing, 1, 0.3f);
                other.ApplyCue(AnimCueKind.Dash, 0, 0f);
                other.ApplyCue(AnimCueKind.Action, 4, 0.5f);
            }, "bản sao không có Animator vẫn nhận cue an toàn");
            Object.Destroy(other.gameObject);
        }

        [Test]
        public void EnemyKinds_CoversFloorEnemiesAndSplitChildren()
        {
            Assert.Greater(EnemyKinds.Count, 5);
            foreach (string def in new[] { "ENM_SlimeMold", "ENM_SporeShooter", "ENM_Beetle" })
            {
                var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefDir + def + ".asset");
                int k = EnemyKinds.Of(d.Prefab.GetComponent<EnemyBrain>());
                Assert.GreaterOrEqual(k, 0, def);
                Assert.AreSame(d.Prefab, EnemyKinds.Prefab(k));
            }
            var slime = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefDir + "ENM_SlimeMold.asset").Prefab.GetComponent<SlimeSplit>();
            Assert.GreaterOrEqual(EnemyKinds.Of(slime.ChildPrefab), 0, "slime con có trong bảng loại");
        }

        [UnityTest]
        public IEnumerator SoloPlay_RunsThroughGameModeSingle()
        {
            NetSession s = NetSession.Instance;
            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(s);
            Assert.IsNotNull(gm);
            if (s.Runner != null) { Task l = s.Leave(); while (!l.IsCompleted) yield return null; }
            GameState prev = gm.State;
            NetSession.AutoSingle = true;
            try
            {
                gm.MarkStateWithoutLoad(GameState.Hub);
                float end = Time.realtimeSinceStartup + 10f;
                while ((s.Runner == null || !s.Runner.IsRunning) && Time.realtimeSinceStartup < end) yield return null;
                Assert.IsNotNull(s.Runner, "vào làng chơi đơn: tự chạy NetworkRunner");
                Assert.AreEqual(Fusion.GameMode.Single, s.Runner.GameMode);
                Assert.IsTrue(NetGate.IsAuthority, "chơi đơn: máy mình mô phỏng quái");
                Assert.IsFalse(s.InParty, "cổng hầm ngục đi đường chơi đơn");
            }
            finally
            {
                NetSession.AutoSingle = false;
                gm.MarkStateWithoutLoad(prev);
            }
            Task leave = s.Leave();
            while (!leave.IsCompleted) yield return null;
            Assert.IsNull(s.Runner);
        }

        [UnityTest]
        public IEnumerator SoloDungeon_SingleRunner_SpawnsRoomState_EnemiesRunLocally()
        {
            Object.Destroy(_player); // dùng nhân vật của scene
            NetSession s = NetSession.Instance;
            if (s.Runner != null) { Task l = s.Leave(); while (!l.IsCompleted) yield return null; }
            Gameplay.Meta.MetaProgress.UseStore(new Gameplay.Meta.MemoryMetaStore());
            NetSession.AutoSingle = true;
            try
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("Village");
                float end = Time.realtimeSinceStartup + 20f;
                while ((s.Runner == null || !s.Runner.IsRunning) && Time.realtimeSinceStartup < end) yield return null;
                Assert.AreEqual(Fusion.GameMode.Single, s.Runner.GameMode);
                Meta_SelectClass();
                Assert.IsTrue(Gameplay.Village.DungeonGate.EnterDungeon());
                end = Time.realtimeSinceStartup + 25f;
                while ((NetScene.Floor == null || NetScene.Floor.Rooms.Count == 0 || NetRoomState.Current == null) && Time.realtimeSinceStartup < end) yield return null;
                Assert.IsNotNull(NetRoomState.Current, "chơi đơn cũng có ảnh chụp phòng (một đường code)");
                Assert.IsTrue(NetRoomState.Current.Object.HasStateAuthority);
                var room = System.Linq.Enumerable.First(NetScene.Floor.Rooms, r => r.Spawner != null && r.Spawner.enabled && r.Node.Type == RoomType.Combat);
                Assert.IsFalse(room.Spawner.IsPuppet);
                CombatRegistry.LocalPlayer.GetComponent<PlayerController>().Teleport(room.transform.position);
                end = Time.realtimeSinceStartup + 15f;
                while (NetRoomState.Current.ActiveSlots == 0 && Time.realtimeSinceStartup < end) yield return null;
                Assert.AreEqual(RoomCombatState.Running, room.Spawner.State);
                Assert.Greater(NetRoomState.Current.ActiveSlots, 0, "quái được gán ô trong ảnh chụp");
                foreach (Health e in CombatRegistry.Enemies) if (e != null && e.TryGetComponent(out EnemyBrain b)) Assert.IsFalse(b.IsPuppet, "chơi đơn: quái thật, không phải con rối");
            }
            finally
            {
                NetSession.AutoSingle = false;
            }
            Task leave = s.Leave();
            while (!leave.IsCompleted) yield return null;
            // Dọn: không để scene/nhân vật/lớp đã chọn ảnh hưởng test sau.
            var empty = UnityEngine.SceneManagement.SceneManager.CreateScene("CoopTestEmpty");
            UnityEngine.SceneManagement.Scene old = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(empty);
            AsyncOperation unload = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(old);
            while (unload != null && !unload.isDone) yield return null;
            Gameplay.Meta.MetaProgress.UseStore(new Gameplay.Meta.MemoryMetaStore());
            GameManager.Instance?.MarkStateWithoutLoad(GameState.Boot);
            PoolService.ClearAll();
        }

        private static void Meta_SelectClass() => Gameplay.Meta.MetaProgress.SelectedClassId = "class.swordsman";
    }
}
#endif
