#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MushroomHollow.Core;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Run;
using MushroomHollow.Gameplay.Village;
using MushroomHollow.UI.Dialogue;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T14 – vòng lặp "về làng → mạnh hơn": nâng cấp áp lên nhân vật, quả máu mang theo, cộng Bào Tử khi hết run, làng → hầm → làng.</summary>
    public class VillageFlowPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";

        private sealed class IdleInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        [SetUp]
        public void SetUp()
        {
            MetaProgress.UseStore(new MemoryMetaStore());
            RunLogger.DirectoryOverride = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mh_village_log"); // không ghi vào run_log.csv thật
        }

        [TearDown]
        public void TearDown()
        {
            RunLogger.DirectoryOverride = null;
            Time.timeScale = 1f;
            MetaProgress.UseStore(new MemoryMetaStore());
        }

        private static GameObject SpawnPlayer()
        {
            var p = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            var input = p.AddComponent<IdleInput>();
            input.Data.AimDirection = Vector2.up;
            p.GetComponent<LocalInputProvider>().enabled = false;
            p.GetComponent<PlayerController>().SetInputSource(input);
            return p;
        }

        [UnityTest]
        public IEnumerator BlacksmithUpgrades_ApplyToCharacter()
        {
            GameObject baseline = SpawnPlayer();
            yield return null;
            int baseMax = baseline.GetComponent<Health>().Max;
            int baseDash = baseline.GetComponent<AbilityRunner>().CooldownOf(AbilitySlot.Dash).MaxCharges;
            Object.Destroy(baseline);
            yield return null;

            MetaProgress.Data.Upgrades[UpgradeCatalog.Damage] = 2;
            MetaProgress.Data.Upgrades[UpgradeCatalog.Health] = 3;
            MetaProgress.Data.Upgrades[UpgradeCatalog.Dash] = 1;
            GameObject p = SpawnPlayer();
            yield return null;
            try
            {
                Assert.AreEqual(baseMax + 30, p.GetComponent<Health>().Max, "+10 máu × 3 cấp");
                Assert.AreEqual(0.10f, p.GetComponent<CombatStats>().DamageBonus, 0.001f, "+5% × 2 cấp");
                Assert.AreEqual(baseDash + 1, p.GetComponent<AbilityRunner>().CooldownOf(AbilitySlot.Dash).MaxCharges, "+1 lượt lướt");

                // Đổi lớp vẫn giữ nâng cấp; mua thêm ở làng thì có hiệu lực ngay.
                var db = GameDatabase.Instance;
                p.GetComponent<PlayerClass>().Apply(db.Find<ClassDefinition>("class.archer"));
                Assert.AreEqual(baseDash + 1, p.GetComponent<AbilityRunner>().CooldownOf(AbilitySlot.Dash).MaxCharges);
                int before = p.GetComponent<Health>().Max;
                MetaProgress.Data.Spores = 1000;
                Assert.IsTrue(MetaProgress.TryBuyUpgrade(UpgradeCatalog.Health));
                Assert.AreEqual(before + 10, p.GetComponent<Health>().Max);
            }
            finally { Object.Destroy(p); }
        }

        [UnityTest]
        public IEnumerator PotionPouch_AutoUsesBelow30Percent()
        {
            GameObject p = SpawnPlayer();
            yield return null;
            bool used = false;
            System.Action<PotionUsed> onUsed = _ => used = true;
            EventBus.Subscribe(onUsed);
            try
            {
                var h = p.GetComponent<Health>();
                // Bỏ giáp (Thân Rễ của Kiếm Sĩ 35%) để số máu sau đòn đúng như tính.
                p.GetComponent<MushroomHollow.Gameplay.Abilities.Swordsman.RootedBodyPassive>().enabled = false;
                h.Armor = 0f;
                p.GetComponent<PotionPouch>().Count = 1;
                h.ApplyDamage(DamageInfo.Simple(h.Max * 0.5f, Team.Enemy));
                Assert.AreEqual(1, p.GetComponent<PotionPouch>().Count, "Còn trên 30% thì chưa dùng");
                yield return new WaitForSeconds(1.5f); // chờ hết bất tử ngắn sau khi trúng đòn
                h.ApplyDamage(DamageInfo.Simple(h.Max * 0.3f, Team.Enemy));
                Assert.AreEqual(0, p.GetComponent<PotionPouch>().Count);
                Assert.IsTrue(used, "Phát PotionUsed (nhiệm vụ không dùng quả máu)");
                Assert.Greater(h.Normalized, 0.5f, "Hồi 40% máu");
            }
            finally
            {
                EventBus.Unsubscribe(onUsed);
                Object.Destroy(p);
            }
        }

        [UnityTest]
        public IEnumerator RunEnd_BanksSpores_60PercentOnDefeat_WithElderBonus()
        {
            var go = new GameObject("Run");
            var run = go.AddComponent<RunManager>();
            typeof(RunManager).GetField("_spores", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(run, 50);
            MetaProgress.Data.Upgrades[UpgradeCatalog.SporeBonus] = 1;
            yield return null;
            try
            {
                run.End(victory: false);
                Assert.AreEqual(30, run.LastSummary.SporesKept, "Gục ngã giữ 60%");
                Assert.AreEqual(33, run.LastSummary.SporesBanked, "+10% Phúc Lành Của Rêu");
                Assert.AreEqual(33, MetaProgress.Spores);
                Assert.AreEqual(33, run.LastSummary.SporesTotal);
                Assert.AreEqual(1, MetaProgress.Get("runs"));
            }
            finally
            {
                Time.timeScale = 1f;
                Object.Destroy(go);
            }
        }

        [UnityTest]
        public IEnumerator Village_TalkBuyEnterDungeon_ThenReturnToVillage()
        {
            SceneManager.LoadScene("Village");
            yield return null;
            yield return null;
            Assert.AreEqual("Village", SceneManager.GetActiveScene().name);
            VillageNpc[] npcs = Object.FindObjectsByType<VillageNpc>(FindObjectsSortMode.None);
            CollectionAssert.AreEquivalent(new[] { NpcRole.Elder, NpcRole.Blacksmith, NpcRole.Apothecary, NpcRole.Snail }, npcs.Select(n => n.Role));
            Assert.IsNotNull(Object.FindFirstObjectByType<ClassStatue>());
            var gate = Object.FindFirstObjectByType<DungeonGate>();
            Assert.IsNotNull(gate);

            // Nói chuyện với Bà Già Rêu lần đầu: hội thoại giới thiệu rồi mới tới bảng nhiệm vụ.
            VillageNpc elder = npcs.First(n => n.Role == NpcRole.Elder);
            var dialogue = Object.FindFirstObjectByType<DialoguePanel>();
            Assert.IsNotNull(dialogue, "PF_Core_Services phải có DialoguePanel");
            elder.Talk();
            yield return null;
            Assert.IsTrue(dialogue.IsOpen);
            StringAssert.Contains("Tiểu Hiệp Sĩ", dialogue.CurrentLine);
            for (int i = 0; i < 10 && dialogue.IsOpen; i++) dialogue.Advance();
            Assert.IsTrue(MetaProgress.HasFlag("seen.elder.intro"));
            Assert.IsTrue(elder.IsOpen, "Hết hội thoại thì mở bảng nhiệm vụ");
            elder.Close();
            yield return null;

            // Chọn lớp ở tượng Cây Mẹ rồi xuống hầm.
            GameObject player = GameObject.Find("Player");
            ClassStatue.Choose(player, GameDatabase.Instance.Find<ClassDefinition>("class.mage"));
            Assert.AreEqual("class.mage", MetaProgress.SelectedClassId);
            gate.Enter();
            float until = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != "Dungeon" && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual("Dungeon", SceneManager.GetActiveScene().name);
            yield return null;
            yield return null;
            RunManager run = RunManager.Instance;
            Assert.IsNotNull(run);
            Assert.IsFalse(run.IsChoosingClass, "Đã chọn lớp ở làng: không hỏi lại");
            var pc = GameObject.Find("Player").GetComponent<PlayerClass>();
            Assert.AreEqual("class.mage", pc.Current.Id);
            Assert.AreEqual(GameState.Run, GameManager.Instance.State);

            run.End(victory: false);
            Assert.AreEqual(GameState.RunSummary, GameManager.Instance.State);
            run.ReturnToVillage();
            until = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != "Village" && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual("Village", SceneManager.GetActiveScene().name, "Hết run về làng");
            yield return null;
            Assert.AreEqual(GameState.Hub, GameManager.Instance.State);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual("class.mage", GameObject.Find("Player").GetComponent<PlayerClass>().Current.Id, "Vào làng giữ lớp đã chọn");
        }
    }
}
#endif
