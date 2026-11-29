#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Run;
using MushroomHollow.UI.Hud;
using MushroomHollow.UI.Rewards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T10: chọn lớp đầu run, chết → màn Gục ngã + log CSV, qua cổng tầng cuối → Hoàn thành, cửa hàng, suối, HUD, minimap.</summary>
    public class RunFlowPlayTests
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
        private RunManager _run;
        private string _logDir;

        private static GameDatabase Db => GameDatabase.Instance;

        private IEnumerator SetUpRun(bool askClass, int seed = 777)
        {
            MushroomHollow.Gameplay.Meta.MetaProgress.UseStore(new MushroomHollow.Gameplay.Meta.MemoryMetaStore()); // mỗi test một tiến trình mới (không mang lớp đã chọn sang)
            _logDir = Path.Combine(Path.GetTempPath(), "mh_run_" + System.Guid.NewGuid().ToString("N"));
            RunLogger.DirectoryOverride = _logDir;

            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            var input = _player.AddComponent<IdleInput>();
            input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(input);

            _director = new GameObject("TestDirector");
            _director.SetActive(false);
            var rm = _director.AddComponent<RoomManager>();
            _floor = _director.AddComponent<FloorManager>();
            Set(_floor, "_buildOnStart", false);
            Set(_floor, "_roomManager", rm);
            Set(_floor, "_debugOverlay", false);
            _floor.Config = AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath);
            _floor.SetPlayer(_player.GetComponent<PlayerController>());
            _run = _director.AddComponent<RunManager>();
            Set(_run, "_floor", _floor);
            Set(_run, "_askClassAtStart", askClass);
            Set(_run, "_deathDelay", 0.2f);
            _director.SetActive(true);
            yield return null;
            _floor.StartRun(seed);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_director != null) Object.Destroy(_director);
            if (_player != null) Object.Destroy(_player);
            PoolService.ClearAll();
            yield return null;
            RunLogger.DirectoryOverride = null;
            if (_logDir != null && Directory.Exists(_logDir)) Directory.Delete(_logDir, true);
            Assert.IsFalse(InputGate.GameplayBlocked, "Không được để kẹt khóa input");
        }

        [UnityTest]
        public IEnumerator RunStart_AsksClass_ThenAppliesChoice()
        {
            yield return SetUpRun(askClass: true);
            var panel = Object.FindFirstObjectByType<RewardChoicePanel>();
            Assert.IsTrue(panel.IsOpen, "Đầu run phải hiện bảng chọn lớp");
            Assert.AreEqual(3, panel.CardCount);
            Assert.IsTrue(_run.IsChoosingClass);
            panel.Cancel(); // không cho hủy
            Assert.IsTrue(panel.IsOpen, "Bảng chọn lớp không đóng bằng Esc");
            panel.Choose(1); // Cung Thủ
            yield return null;
            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual("class.archer", _player.GetComponent<PlayerClass>().Current.Id);
            Assert.IsFalse(_run.IsChoosingClass);
        }

        [UnityTest]
        public IEnumerator Death_EndsRun_ShowsDefeat_WritesCsv()
        {
            yield return SetUpRun(askClass: false);
            var health = _player.GetComponent<Health>();
            var dummyEnemy = new GameObject("Killer");
            health.ApplyDamage(DamageInfo.Simple(99999f, Team.Enemy, dummyEnemy));
            yield return new WaitForSecondsRealtime(0.4f);

            Assert.IsTrue(_run.HasEnded);
            Assert.IsFalse(_run.LastSummary.Victory);
            Assert.AreEqual(0f, Time.timeScale, "Màn kết thúc dừng game");
            Assert.AreEqual("Killer", _run.LastSummary.CauseOfDeath);
            var panel = Object.FindFirstObjectByType<RunEndPanel>();
            Assert.IsTrue(panel.IsOpen);
            StringAssert.Contains("Gục ngã", panel.StatsText);

            string csv = Path.Combine(_logDir, RunLogger.FileName);
            Assert.IsTrue(File.Exists(csv), "Phải ghi log CSV");
            Assert.AreEqual(2, File.ReadAllLines(csv).Length);

            // Dọn: thoát màn kết thúc mà không nạp lại scene test.
            panel.Hide();
            Object.Destroy(dummyEnemy);
            _director.SetActive(false); // RunManager.OnDisable trả khóa input
        }

        [UnityTest]
        public IEnumerator FinalFloorPortal_EndsRunWithVictory()
        {
            yield return SetUpRun(askClass: false);
            _floor.FinalFloor = 1;
            RoomInstance boss = _floor.RoomOf(_floor.Graph.Boss);
            boss.gameObject.SetActive(true);
            ExitPortal portal = boss.GetComponentInChildren<ExitPortal>(true);
            portal.gameObject.SetActive(true);
            portal.Use();
            yield return null;
            yield return null;
            Assert.IsTrue(_run.HasEnded);
            Assert.IsTrue(_run.LastSummary.Victory);
            Assert.AreEqual(1, _floor.Floor, "Tầng cuối: không sinh tầng mới");
            Object.FindFirstObjectByType<RunEndPanel>().Hide();
            _director.SetActive(false);
        }

        [UnityTest]
        public IEnumerator Shop_BuyItemPotionBoon_Reroll()
        {
            yield return SetUpRun(askClass: false);
            var shopGo = new GameObject("Shop");
            shopGo.transform.position = _player.transform.position + Vector3.right;
            var shop = shopGo.AddComponent<ShopKeeper>();
            shop.Stock(99);
            var wallet = _player.GetComponent<Wallet>();
            var inv = _player.GetComponent<Inventory>();
            var health = _player.GetComponent<Health>();
            wallet.AddGold(500);

            ItemDefinition item = shop.ItemAt(1);
            Assert.IsNotNull(item);
            Assert.IsTrue(shop.Buy(_player, 1));
            Assert.AreEqual(500 - ShopKeeper.CommonPrice, wallet.Gold);
            Assert.AreEqual(1, inv.StacksOf(item));
            Assert.IsFalse(shop.Buy(_player, 1), "Mỗi món mua 1 lần");

            health.ApplyDamage(DamageInfo.Simple(60f, Team.Enemy));
            int hp = health.Current;
            Assert.IsTrue(shop.Buy(_player, 0), "Quả máu lớn");
            Assert.Greater(health.Current, hp);

            Assert.IsTrue(shop.Buy(_player, 4), "Phước lành ngẫu nhiên");
            Assert.AreEqual(1, _player.GetComponent<Gameplay.Boons.BoonCollection>().Boons.Count);

            int gold = wallet.Gold;
            Assert.IsTrue(shop.Buy(_player, shop.SlotCount)); // làm mới 25
            Assert.AreEqual(gold - 25, wallet.Gold);
            Assert.AreEqual(50, shop.RerollPrice, "Làm mới lần sau đắt hơn 25");
            Assert.IsFalse(shop.IsSold(1), "Làm mới thì có hàng mới");
            Assert.IsTrue(shop.IsSold(0), "Quả máu không đổi khi làm mới");

            wallet.TrySpend(wallet.Gold);
            Assert.IsFalse(shop.Buy(_player, 2), "Không đủ tiền");
            Object.Destroy(shopGo);
        }

        [UnityTest]
        public IEnumerator Spring_HealsOnce()
        {
            yield return SetUpRun(askClass: false);
            var go = new GameObject("Spring");
            var spring = go.AddComponent<SpringFountain>();
            var health = _player.GetComponent<Health>();
            health.ApplyDamage(DamageInfo.Simple(100f, Team.Enemy));
            int hp = health.Current;
            Assert.IsTrue(spring.Use(_player, 0));
            Assert.AreEqual(Mathf.Min(health.Max, hp + Mathf.RoundToInt(health.Max * 0.3f)), health.Current);
            Assert.IsFalse(spring.Use(_player, 0), "Suối chỉ dùng 1 lần");
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator Hud_BindsPlayer_Minimap_ShowsStartAndBoss_PromptNearShop()
        {
            yield return SetUpRun(askClass: false);
            yield return null;
            var hud = Object.FindFirstObjectByType<GameHud>();
            Assert.IsNotNull(hud, "HUD phải có trên PF_Core_Services");
            Assert.IsTrue(hud.IsBound);
            var map = Object.FindFirstObjectByType<MinimapView>();
            map.Refresh();
            Assert.IsTrue(map.IsShown(_floor.Graph.Start.Id));
            Assert.IsTrue(map.IsShown(_floor.Graph.Boss.Id), "Phòng Boss luôn hiện");
            Assert.Less(map.VisibleRoomCount, _floor.Rooms.Count, "Phòng chưa khám phá thì chưa hiện");

            var shopGo = new GameObject("Shop");
            shopGo.transform.position = _player.transform.position;
            shopGo.AddComponent<ShopKeeper>();
            yield return null;
            yield return null;
            Assert.AreEqual("Bấm E để mua đồ", hud.PromptText);
            Object.Destroy(shopGo);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
