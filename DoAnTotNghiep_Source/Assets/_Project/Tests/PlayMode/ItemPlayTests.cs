#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MushroomHollow.Core;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Rewards;
using MushroomHollow.UI.Rewards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T8: vật phẩm và phước lành hoạt động trên nhân vật thật, Hạt Vàng, luồng quả cầu thưởng → bảng 3 thẻ.</summary>
    public class ItemPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string DummyPrefab = "Assets/_Project/Prefabs/Enemies/PF_Enemy_TrainingDummy.prefab";
        private const string PickupDir = "Assets/_Project/Prefabs/Pickups/";

        private sealed class ScriptedInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
            private int _pressFrame = -1;

            public void Press(PlayerButtons b)
            {
                Data.Pressed |= b;
                Data.Held |= b;
                _pressFrame = Time.frameCount;
            }

            private void LateUpdate()
            {
                if (Time.frameCount <= _pressFrame) return;
                Data.Pressed = PlayerButtons.None;
            }
        }

        private GameObject _ground, _player, _dummy;
        private ScriptedInput _input;
        private Health _health;
        private Inventory _inventory;

        private static GameDatabase Db => GameDatabase.Instance;
        private static ItemDefinition Item(string id) => Db.Find<ItemDefinition>(id);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.layer = PhysicsLayers.Environment;
            _ground.transform.localScale = new Vector3(40f, 1f, 40f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _input = _player.AddComponent<ScriptedInput>();
            _input.Data.AimDirection = Vector2.up;
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(_input);
            _health = _player.GetComponent<Health>();
            _inventory = _player.GetComponent<Inventory>();
            _dummy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefab), new Vector3(0f, 0f, 1.8f), Quaternion.Euler(0f, 180f, 0f));
            _dummy.AddComponent<StatusEffectHandler>();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_dummy);
            Object.Destroy(_ground);
            foreach (RewardOrb o in Object.FindObjectsByType<RewardOrb>(FindObjectsSortMode.None)) Object.Destroy(o.gameObject);
            PoolService.ClearAll();
            yield return null;
            Assert.IsFalse(InputGate.GameplayBlocked, "Không được để kẹt khóa input");
        }

        [UnityTest]
        public IEnumerator StatItems_ApplyToRealComponents()
        {
            int max = _health.Max, cur = _health.Current;
            float speed = _player.GetComponent<PlayerController>().MoveSpeed;
            _inventory.Add(Item("item.red_cap"));
            _inventory.Add(Item("item.red_cap"));
            Assert.AreEqual(max + 30, _health.Max, "Nấm Đỏ ×2: +30 máu tối đa");
            Assert.AreEqual(cur + 30, _health.Current, "Máu hiện tại cũng tăng theo");

            _inventory.Add(Item("item.wind_feather"));
            Assert.AreEqual(speed * 1.08f, _player.GetComponent<PlayerController>().MoveSpeed, 0.001f);

            _inventory.Add(Item("item.halo_ring"));
            var runner = _player.GetComponent<AbilityRunner>();
            Assert.AreEqual(0.7f, runner.CooldownMultiplier, 0.001f);
            Assert.AreEqual(3f * 0.7f, runner.CooldownOf(AbilitySlot.Dash).Cooldown, 0.001f, "Lao Tới 3 s → 2,1 s");
            Assert.IsFalse(_inventory.Add(Item("item.halo_ring")), "Huyền thoại không cộng dồn");

            // Đổi lớp vẫn giữ vật phẩm.
            _player.GetComponent<PlayerClass>().Apply(Db.Classes.First(c => c.Id == "class.archer"));
            Assert.AreEqual(95 + 30, _health.Max, "Đổi lớp: máu gốc mới + vật phẩm");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SecondHeart_RevivesOnce()
        {
            _inventory.Add(Item("item.second_heart"));
            _health.ApplyDamage(DamageInfo.Simple(9999f, Team.Enemy));
            Assert.IsFalse(_health.IsDead, "Trái Tim Thứ Hai phải hồi sinh");
            Assert.AreEqual(Mathf.RoundToInt(_health.Max * 0.5f), _health.Current);
            _player.GetComponent<Invulnerability>().Clear();
            _health.ApplyDamage(DamageInfo.Simple(9999f, Team.Enemy));
            Assert.IsTrue(_health.IsDead, "Chỉ hồi sinh 1 lần");
            yield return null;
        }

        [UnityTest]
        public IEnumerator StormEye_ChainsToNearbyEnemy()
        {
            for (int i = 0; i < 10; i++) _inventory.Add(Item("item.storm_eye")); // 100%
            var other = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefab), new Vector3(3f, 0f, 3f), Quaternion.identity);
            var otherHealth = other.GetComponent<Health>();
            yield return null;
            var info = DamageInfo.Simple(20f, Team.Player, _player);
            _dummy.GetComponentInChildren<Hurtbox>().ReceiveHit(info);
            Assert.Less(otherHealth.Current, otherHealth.Max, "Sét phải lan sang quái gần");
            Assert.AreEqual(1, _player.GetComponent<ItemProcHandler>().ChainProcs);
            Object.Destroy(other);
        }

        [UnityTest]
        public IEnumerator ThornShell_ReflectsMelee_MagicDewHealsOnKill()
        {
            _inventory.Add(Item("item.thorn_shell"));
            var dummyHealth = _dummy.GetComponent<Health>();
            var hit = DamageInfo.Simple(40f, Team.Enemy, _dummy);
            hit.Direction = Vector3.back;
            _health.ApplyDamage(hit);
            Assert.Less(dummyHealth.Current, dummyHealth.Max, "Vỏ Ốc Gai phản sát thương cận chiến");

            _inventory.Add(Item("item.magic_dew"));
            int before = _health.Current;
            dummyHealth.ApplyDamage(DamageInfo.Simple(9999f, Team.Player, _player));
            Assert.AreEqual(before + 2, _health.Current, "Giọt Sương: hạ quái hồi 2 máu");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Gold_MagnetsAndCountsWithPouchBonus()
        {
            var gold = AssetDatabase.LoadAssetAtPath<Pickup>(PickupDir + "PF_Pickup_Gold.prefab");
            var wallet = _player.GetComponent<Wallet>();
            for (int i = 0; i < 5; i++)
            {
                Pickup p = PoolService.Spawn(gold, _player.transform.position + new Vector3(2f, 0f, i * 0.3f), Quaternion.identity);
                p.Launch(1, Vector3.zero);
            }
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(5, wallet.Gold, "Vàng trong 3 m tự bay về");

            _inventory.Add(Item("item.gold_pouch"));
            for (int i = 0; i < 5; i++) wallet.AddGold(1);
            Assert.AreEqual(11, wallet.Gold, "Túi Hạt Vàng: +20% (5 × 1,2 = 6)");
        }

        [UnityTest]
        public IEnumerator RewardOrb_PressE_ChooseCard_AddsItem_AndUnblocksInput()
        {
            var panel = Object.FindFirstObjectByType<RewardChoicePanel>();
            Assert.IsNotNull(panel, "Bảng chọn thưởng phải có trên PF_Core_Services");
            var orbPrefab = AssetDatabase.LoadAssetAtPath<RewardOrb>(PickupDir + "PF_RewardOrb.prefab");
            RewardOrb orb = PoolService.Spawn(orbPrefab, _player.transform.position + Vector3.right, Quaternion.identity);
            orb.Setup(RewardKind.Item, RewardRoller.RollItems(new SeededRandom(5), Db.Items, _inventory.StacksOf));

            _input.Press(PlayerButtons.Interact);
            yield return null;
            yield return null;
            Assert.IsTrue(panel.IsOpen, "Bấm E gần quả cầu phải mở bảng 3 thẻ");
            Assert.IsTrue(InputGate.GameplayBlocked, "Mở bảng thì chặn input gameplay");

            ItemDefinition chosen = orb.Offers[1].Item;
            panel.Choose(1);
            yield return null;
            Assert.IsFalse(panel.IsOpen);
            Assert.IsFalse(InputGate.GameplayBlocked);
            Assert.AreEqual(1, _inventory.StacksOf(chosen), "Nhận đúng vật phẩm đã chọn");
            Assert.IsFalse(orb.gameObject.activeSelf, "Quả cầu biến mất sau khi chọn");
        }

        [UnityTest]
        public IEnumerator RewardOrb_CancelKeepsOrb()
        {
            var panel = Object.FindFirstObjectByType<RewardChoicePanel>();
            var orbPrefab = AssetDatabase.LoadAssetAtPath<RewardOrb>(PickupDir + "PF_RewardOrb.prefab");
            RewardOrb orb = PoolService.Spawn(orbPrefab, _player.transform.position, Quaternion.identity);
            orb.Setup(RewardKind.Item, RewardRoller.RollItems(new SeededRandom(9), Db.Items, _inventory.StacksOf));
            orb.Open(_player);
            yield return null;
            panel.Cancel();
            yield return null;
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(orb.gameObject.activeSelf && !orb.Taken, "Đóng bảng thì quả cầu vẫn còn");
            Assert.IsFalse(InputGate.GameplayBlocked);
            PoolService.Release(orb.gameObject);
        }

        [UnityTest]
        public IEnumerator Boon_WideSlam_ReachesFartherEnemy()
        {
            var boons = _player.GetComponent<BoonCollection>();
            var energy = _player.GetComponent<PlayerEnergy>();
            var dummyHealth = _dummy.GetComponent<Health>();
            _dummy.transform.position = new Vector3(0f, 0f, 3.3f); // tâm Đại Chấn ở z=0,6 → cách 2,7 m: ngoài bán kính 2 (+0,4)
            yield return new WaitForFixedUpdate();
            yield return null;

            energy.Add(100f);
            _input.Press(PlayerButtons.Special);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(dummyHealth.Max, dummyHealth.Current, "Không có phước lành: trượt");

            Assert.AreEqual(1, boons.Add(Db.Find<BoonDefinition>("boon.wide_slam")));
            energy.Add(100f);
            _input.Press(PlayerButtons.Special);
            yield return new WaitForSeconds(0.8f);
            Assert.Less(dummyHealth.Current, dummyHealth.Max, "Chấn Động Lan: bán kính ×1,5 → trúng");
            Assert.AreEqual(2, boons.Add(Db.Find<BoonDefinition>("boon.wide_slam")), "Nhận lại → cấp 2");
            Assert.AreEqual(0, boons.Add(Db.Find<BoonDefinition>("boon.wide_slam")), "Tối đa cấp 2");
        }

        [UnityTest]
        public IEnumerator Boon_BlinkBlast_DamagesAtDestination()
        {
            var pc = _player.GetComponent<PlayerClass>();
            pc.Apply(Db.Classes.First(c => c.Id == "class.mage"));
            yield return null;
            _player.GetComponent<BoonCollection>().Add(Db.Find<BoonDefinition>("boon.blink_blast"));
            var dummyHealth = _dummy.GetComponent<Health>();
            _dummy.transform.position = new Vector3(0f, 0f, 6.3f);
            // Dời bằng transform: phải chờ một bước vật lý để collider cập nhật, nếu không kiểm tra va chạm thấy vị trí cũ.
            yield return new WaitForFixedUpdate();
            yield return null;
            _input.Press(PlayerButtons.Dash); // đứng yên → dịch chuyển theo hướng ngắm (+z) 6 m
            yield return null;
            yield return null;
            Assert.Less(dummyHealth.Current, dummyHealth.Max, "Dịch Chuyển Nổ phải gây sát thương ở điểm đến");
        }
    }
}
#endif
