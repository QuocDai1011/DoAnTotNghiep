#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>
    /// T6: ghép tầng từ seed, vào phòng → cửa khóa → giết hết quái → cửa mở, chỉ bật phòng gần, đi hết một tầng.
    /// </summary>
    public class DungeonFloorPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string FloorConfigPath = "Assets/_Project/Data/Floors/FLR_Floor1.asset";

        private sealed class IdleInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private GameObject _director, _player;
        private FloorManager _floor;
        private PlayerController _controller;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            var input = _player.AddComponent<IdleInput>();
            input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _controller = _player.GetComponent<PlayerController>();
            _controller.SetInputSource(input);
            _player.GetComponent<Invulnerability>().PushLock(); // test chỉ đo luồng phòng, không để người chơi chết

            _director = new GameObject("TestDirector");
            _director.SetActive(false);
            var rm = _director.AddComponent<RoomManager>();
            _floor = _director.AddComponent<FloorManager>();
            Set(_floor, "_buildOnStart", false);
            Set(_floor, "_roomManager", rm);
            Set(_floor, "_debugOverlay", false);
            _floor.Config = AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath);
            _floor.SetPlayer(_controller);
            _director.SetActive(true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Object.Destroy(_director);
            Object.Destroy(_player);
            PoolService.ClearAll();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Floor_Builds_AndOnlyCurrentAndAdjacentRoomsAreActive()
        {
            _floor.StartRun(123456);
            yield return null;
            yield return null;

            Assert.IsTrue(_floor.Generation.IsValid);
            Assert.AreEqual(_floor.Graph.Count, _floor.Rooms.Count, "Mỗi ô phải có một phòng");
            RoomInstance start = _floor.RoomOf(_floor.Graph.Start);
            Assert.AreSame(start, _floor.RoomManager.Current);
            Assert.AreEqual(1 + start.Node.Neighbors.Count, _floor.RoomManager.ActiveRoomCount, "Chỉ bật phòng hiện tại + phòng kề");
            Assert.Less(_floor.LastBuildMs, 1000.0, "Ghép tầng phải nhanh");
            Debug.Log($"[DungeonFloorPlayTests] ghép tầng {_floor.Rooms.Count} phòng trong {_floor.LastBuildMs:0.0} ms");

            // Cửa: dùng thì mở (tường chắn tắt), thừa thì tường chắn bật.
            foreach (RoomInstance r in _floor.Rooms)
                foreach (DoorSocket s in r.Sockets)
                    Assert.AreEqual((r.Node.Doors & s.Direction) != 0, s.IsUsed, $"{r.name} cửa {s.Direction}");

            // Phòng không có quái (Bắt đầu) được dọn ngay → hiện biểu tượng phòng kế tiếp.
            Assert.IsTrue(start.IsCleared);
            foreach (DoorSocket s in start.Sockets.Where(s => s.IsUsed))
                Assert.IsTrue(s.GetComponentInChildren<RoomIcon>(true).gameObject.activeSelf, "Phải hiện biểu tượng trên cửa " + s.Direction);
        }

        [UnityTest]
        public IEnumerator CombatRoom_LocksOnEnter_UnlocksWhenCleared()
        {
            _floor.StartRun(98765);
            yield return null;
            RoomInstance room = _floor.Rooms.First(r => r.HasCombat);
            yield return EnterRoom(room);

            Assert.AreEqual(RoomCombatState.Running, room.Spawner.State, "Vào phòng có quái thì trận phải bắt đầu");
            foreach (DoorSocket s in room.Sockets.Where(s => s.IsUsed))
                Assert.IsTrue(s.Gate.activeSelf, "Cửa phải khóa: " + s.Direction);

            yield return ClearRoom(room, 30f);
            Assert.IsTrue(room.IsCleared);
            foreach (DoorSocket s in room.Sockets.Where(s => s.IsUsed))
                Assert.IsFalse(s.Gate.activeSelf, "Dọn sạch thì cửa phải mở: " + s.Direction);
        }

        [UnityTest]
        public IEnumerator WalkWholeFloor_ClearBoss_ThenExitToNextFloor()
        {
            Time.timeScale = 4f;
            _floor.FinalFloor = 3; // T10: tầng cuối là thắng run; test này kiểm tra việc sang tầng 2
            _floor.StartRun(424242);
            yield return null;

            // Đi lần lượt theo độ sâu (BFS): luôn đi qua phòng đã dọn để tới phòng mới, như người chơi thật.
            foreach (RoomInstance room in _floor.Rooms.OrderBy(r => r.Node.Depth).ToList())
            {
                yield return EnterRoom(room);
                Assert.AreSame(room, _floor.RoomManager.Current, "RoomManager phải nhận ra phòng " + room.name);
                Assert.IsTrue(room.gameObject.activeSelf);
                if (room.HasCombat) yield return ClearRoom(room, 40f);
                Assert.IsTrue(room.IsCleared, room.name + " chưa được dọn");
            }

            RoomInstance boss = _floor.RoomOf(_floor.Graph.Boss);
            ExitPortal portal = boss.GetComponentInChildren<ExitPortal>(true);
            Assert.IsNotNull(portal);
            Assert.IsTrue(portal.gameObject.activeInHierarchy, "Dọn phòng Boss xong phải hiện cổng xuống tầng");

            portal.Use();
            yield return null;
            yield return null;
            Assert.AreEqual(2, _floor.Floor, "Qua cổng phải sang tầng 2");
            Assert.AreSame(_floor.RoomOf(_floor.Graph.Start), _floor.RoomManager.Current);
        }

        [UnityTest]
        public IEnumerator TwoFloors_Floor2UsesCrystalCave_AndBossPortalWinsRun()
        {
            Time.timeScale = 4f;
            var f1 = AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath);
            var f2 = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Project/Data/Floors/FLR_Floor2.asset");
            Set(_floor, "_floorConfigs", new[] { f1, f2 });
            _floor.FinalFloor = 2;
            bool won = false;
            System.Action<FinalFloorCleared> onWin = _ => won = true;
            EventBus.Subscribe(onWin);
            try
            {
                _floor.StartRun(777001);
                yield return null;
                Assert.AreSame(f1, _floor.CurrentConfig);
                Assert.AreEqual(1f, EnemyScaling.HealthMultiplier);

                EventBus.Publish(new FloorExitRequested()); // như bước qua cổng sau boss Tầng 1
                yield return null;
                yield return null;
                Assert.AreEqual(2, _floor.Floor);
                Assert.AreSame(f2, _floor.CurrentConfig, "Tầng 2 dùng FLR_Floor2");
                Assert.AreEqual(1.6f, EnemyScaling.HealthMultiplier, 0.001f, "Hệ số máu quái Tầng 2");
                Assert.IsTrue(_floor.Rooms.All(r => r.Template.Id.StartsWith("room.f2.")), "Mọi phòng là phòng mẫu Hang Pha Lê");

                foreach (RoomInstance room in _floor.Rooms.OrderBy(r => r.Node.Depth).ToList())
                {
                    yield return EnterRoom(room);
                    if (room.HasCombat) yield return ClearRoom(room, 40f);
                    Assert.IsTrue(room.IsCleared, room.name + " chưa được dọn");
                }
                ExitPortal portal = _floor.RoomOf(_floor.Graph.Boss).GetComponentInChildren<ExitPortal>(true);
                Assert.IsTrue(portal.gameObject.activeInHierarchy, "Hạ Nhện Pha Lê xong phải hiện cổng");
                portal.Use();
                yield return null;
                yield return null;
                Assert.IsTrue(won, "Qua cổng ở tầng cuối (Tầng 2) là thắng run");
            }
            finally
            {
                EventBus.Unsubscribe(onWin);
                EnemyScaling.Set(1f, 1f);
            }
        }

        [UnityTest]
        public IEnumerator ThreeFloors_Floor3UsesMotherTreeCore_AndHeartPortalWinsRun()
        {
            Time.timeScale = 4f;
            string dir = "Assets/_Project/Data/Floors/";
            var cfgs = new[] { "FLR_Floor1", "FLR_Floor2", "FLR_Floor3" }.Select(n => AssetDatabase.LoadAssetAtPath<FloorConfig>(dir + n + ".asset")).ToArray();
            Set(_floor, "_floorConfigs", cfgs);
            _floor.FinalFloor = 3;
            bool won = false;
            System.Action<FinalFloorCleared> onWin = _ => won = true;
            EventBus.Subscribe(onWin);
            try
            {
                _floor.StartRun(313131);
                yield return null;
                for (int f = 2; f <= 3; f++)
                {
                    EventBus.Publish(new FloorExitRequested());
                    yield return null;
                    yield return null;
                    Assert.AreEqual(f, _floor.Floor);
                    Assert.IsFalse(won, "Chưa tới tầng cuối thì chưa thắng");
                }
                Assert.AreSame(cfgs[2], _floor.CurrentConfig, "Tầng 3 dùng FLR_Floor3");
                Assert.AreEqual(2.3f, EnemyScaling.HealthMultiplier, 0.001f, "Hệ số máu quái Tầng 3");
                Assert.IsTrue(_floor.Rooms.All(r => r.Template.Id.StartsWith("room.f3.")));

                foreach (RoomInstance room in _floor.Rooms.OrderBy(r => r.Node.Depth).ToList())
                {
                    yield return EnterRoom(room);
                    if (room.HasCombat) yield return ClearRoom(room, 60f);
                    Assert.IsTrue(room.IsCleared, room.name + " chưa được dọn");
                }
                ExitPortal portal = _floor.RoomOf(_floor.Graph.Boss).GetComponentInChildren<ExitPortal>(true);
                Assert.IsTrue(portal.gameObject.activeInHierarchy, "Hạ Trái Tim Mốc xong phải hiện cổng");
                portal.Use();
                yield return null;
                yield return null;
                Assert.IsTrue(won, "Qua cổng Tầng 3 là thắng run");
            }
            finally
            {
                EventBus.Unsubscribe(onWin);
                EnemyScaling.Set(1f, 1f);
            }
        }

        private IEnumerator EnterRoom(RoomInstance room)
        {
            _controller.Teleport(room.transform.position + new Vector3(-2.5f, 0.05f, -2.5f));
            yield return null;
            yield return null;
        }

        private static IEnumerator ClearRoom(RoomInstance room, float timeout)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (!room.IsCleared && Time.realtimeSinceStartup < until)
            {
                // Phòng Boss (T9): trận boss thay cho đợt quái → hạ boss khi đã xuất hiện.
                if (room.Encounter is MushroomHollow.Gameplay.Enemies.Boss.BossEncounter boss)
                {
                    if (boss.Boss != null && boss.Boss.IsActive && !boss.Boss.Health.IsDead)
                        boss.Boss.Health.ApplyDamage(DamageInfo.Simple(99999f, Team.Player));
                }
                else if (room.Spawner != null)
                {
                    foreach (EnemyBrain e in room.Spawner.Alive.ToArray())
                        if (e != null && !e.Health.IsDead) e.Health.ApplyDamage(DamageInfo.Simple(9999f, Team.Player));
                }
                yield return null;
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
