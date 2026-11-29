#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Stats;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T15 – hiệu ứng vật phẩm mới, quái tinh anh (4 thuộc tính), màn chọn khe lưu.</summary>
    public class AlphaPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string Enemies = "Assets/_Project/Prefabs/Enemies/";

        private sealed class TestInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private GameObject _ground, _player;
        private Health _ph;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MetaProgress.UseStore(new MemoryMetaStore());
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
            _ph = _player.GetComponent<Health>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Object.Destroy(_player);
            Object.Destroy(_ground);
            PoolService.ClearAll();
            yield return null;
        }

        private static ItemDefinition Item(string id) => GameDatabase.Instance.Find<ItemDefinition>(id);

        private void Give(string id, int stacks = 1)
        {
            var inv = _player.GetComponent<Inventory>();
            for (int i = 0; i < stacks; i++) Assert.IsTrue(inv.Add(Item(id)), id);
        }

        private static Health Dummy(Vector3 pos, int hp = 500)
        {
            var go = new GameObject("EnemyDummy");
            go.transform.position = pos;
            var h = go.AddComponent<Health>();
            h.Team = Team.Enemy;
            h.SetMaxHealth(hp, true);
            var hb = new GameObject("Hurtbox") { layer = PhysicsLayers.EnemyHurtbox };
            hb.transform.SetParent(go.transform, false);
            var col = hb.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = Vector3.up * 0.6f;
            col.radius = 0.5f;
            hb.AddComponent<Hurtbox>();
            return h;
        }

        private DamageInfo PlayerHit(float amount) => DamageInfo.Simple(amount, Team.Player, _player);

        [UnityTest]
        public IEnumerator Items_CritDamage_LifeSteal_GoldOnKill()
        {
            float baseCrit = _player.GetComponent<CombatStats>().CritMultiplier;
            Give("item.wolf_fang", 2);
            Assert.AreEqual(baseCrit + 0.30f, _player.GetComponent<CombatStats>().CritMultiplier, 0.001f, "Nanh Sói ×2: +30% sát thương chí mạng");

            Give("item.leech_root");
            Give("item.coin_cap");
            _ph.ApplyDamage(DamageInfo.Simple(50f, Team.Enemy));
            int hp = _ph.Current;
            Health d = Dummy(new Vector3(3f, 0f, 3f), 200);
            d.ApplyDamage(PlayerHit(100f));
            Assert.AreEqual(hp + 3, _ph.Current, "Hút 3% của 100 sát thương");
            var wallet = _player.GetComponent<Wallet>();
            int gold = wallet.Gold;
            d.ApplyDamage(PlayerHit(500f));
            Assert.AreEqual(gold + 1, wallet.Gold, "Túi Nấm Vàng: +1 Hạt Vàng khi hạ quái");
            Object.Destroy(d.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Items_ExplodeOnKill_DashLightning_RoomShield_LowHealth()
        {
            Give("item.boom_cap", 9); // 20% + 8×10% = 100%
            Health victim = Dummy(new Vector3(4f, 0f, 4f), 10);
            Health neighbour = Dummy(new Vector3(5f, 0f, 4.5f), 200);
            yield return new WaitForFixedUpdate();
            victim.ApplyDamage(PlayerHit(50f));
            Assert.AreEqual(1, _player.GetComponent<ItemProcHandler>().Explosions);
            Assert.Less(neighbour.Current, neighbour.Max, "Nấm Nổ Bom: quái bên cạnh trúng vụ nổ");

            Give("item.storm_tail");
            int before = neighbour.Current;
            _player.GetComponent<PlayerController>().Teleport(new Vector3(3f, 0.05f, 3f));
            _player.GetComponent<PlayerController>().StartDash(Vector3.forward, 2f, 0.2f);
            Assert.Less(neighbour.Current, before, "Lông Đuôi Sét: lướt thì sét đánh quái gần");

            Give("item.dew_bell");
            EventBus.Publish(new RoomCombatStarted(null));
            Assert.AreEqual(15, _ph.Shield, "Chuông Gió Sương: khiên 15 khi vào phòng chiến đấu");
            _ph.ClearShield();

            Give("item.snail_charm");
            _player.GetComponent<MushroomHollow.Gameplay.Abilities.Swordsman.RootedBodyPassive>().enabled = false;
            _ph.Armor = 0f;
            _ph.SetMaxHealth(100, refill: false);
            _ph.ApplyDamage(DamageInfo.Simple(_ph.Current - 30, Team.Enemy, null));
            yield return new WaitForSeconds(1.5f);
            int hp = _ph.Current;
            _ph.ApplyDamage(DamageInfo.Simple(20f, Team.Enemy));
            Assert.AreEqual(hp - 17, _ph.Current, "Bùa Vỏ Ốc: dưới 40% máu giảm 15% sát thương");
            Object.Destroy(victim.gameObject);
            Object.Destroy(neighbour.gameObject);
        }

        [UnityTest]
        public IEnumerator Elite_Swift_ScalesHealthAndSpeed_RevertsInPool()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + "PF_Enemy_Golem.prefab");
            GameObject golem = PoolService.Spawn(prefab, new Vector3(6f, 0f, 6f), Quaternion.identity);
            var brain = golem.GetComponent<EnemyBrain>();
            int baseMax = golem.GetComponent<Health>().Max;
            Vector3 baseScale = golem.transform.localScale;
            EliteModifier.Make(brain, EliteAffix.Swift);
            Assert.AreEqual(baseMax * 3, golem.GetComponent<Health>().Max, "Máu ×3");
            Assert.AreEqual(baseScale.x * 1.4f, golem.transform.localScale.x, 0.001f, "To ×1,4");
            Assert.AreEqual(1.4f, brain.SpeedMultiplier, 0.001f);
            Assert.AreEqual(1.4f, brain.AttackSpeedMultiplier, 0.001f);
            yield return null;
            PoolService.Release(golem);
            yield return null;
            GameObject again = PoolService.Spawn(prefab, new Vector3(6f, 0f, 6f), Quaternion.identity);
            Assert.AreSame(golem, again, "Lấy lại đúng đối tượng trong pool");
            Assert.IsNull(again.GetComponent<EliteModifier>(), "Trả về pool thì hết tinh anh");
            Assert.AreEqual(baseMax, again.GetComponent<Health>().Max);
            Assert.AreEqual(baseScale, again.transform.localScale);
            Assert.AreEqual(1f, again.GetComponent<EnemyBrain>().SpeedMultiplier);
        }

        [UnityTest]
        public IEnumerator Elite_Reflective_Vampiric_Explosive()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + "PF_Enemy_Golem.prefab");
            // Khiên Phản: trong cửa sổ 1 s chặn đòn và phản sát thương.
            GameObject a = PoolService.Spawn(prefab, new Vector3(8f, 0f, 8f), Quaternion.identity);
            EliteModifier ra = EliteModifier.Make(a.GetComponent<EnemyBrain>(), EliteAffix.Reflective);
            float until = Time.time + 3f;
            while (!ra.IsReflecting && Time.time < until) yield return null;
            Assert.IsTrue(ra.IsReflecting);
            int playerHp = _ph.Current, eliteHp = a.GetComponent<Health>().Current;
            a.GetComponent<Health>().ApplyDamage(PlayerHit(40f));
            Assert.AreEqual(eliteHp, a.GetComponent<Health>().Current, "Khiên Phản chặn đòn");
            Assert.Less(_ph.Current, playerHp, "Phản sát thương về người đánh");

            // Hút Máu: đánh trúng người chơi thì hồi máu.
            GameObject b = PoolService.Spawn(prefab, new Vector3(-8f, 0f, 8f), Quaternion.identity);
            EliteModifier.Make(b.GetComponent<EnemyBrain>(), EliteAffix.Vampiric);
            Health bh = b.GetComponent<Health>();
            bh.ApplyDamage(PlayerHit(100f));
            int hurt = bh.Current;
            yield return new WaitForSeconds(1.5f);
            _ph.ApplyDamage(DamageInfo.Simple(20f, Team.Enemy, b));
            Assert.Greater(bh.Current, hurt, "Hút Máu hồi 30% sát thương gây ra");

            // Dọn 2 tinh anh trên (đòn Proc không bị Khiên Phản chặn) để không ai đánh người chơi lúc đo vụ nổ.
            foreach (GameObject g in new[] { a, b })
            {
                DamageInfo kill = PlayerHit(99999f);
                kill.Flags = DamageFlags.Proc;
                g.GetComponent<Health>().ApplyDamage(kill);
            }

            // Nổ Tung: chết thì nổ 3 m sau 1 s.
            GameObject c = PoolService.Spawn(prefab, new Vector3(0f, 0f, 0f), Quaternion.identity);
            EliteModifier.Make(c.GetComponent<EnemyBrain>(), EliteAffix.Explosive);
            _player.GetComponent<PlayerController>().Teleport(new Vector3(1.5f, 0.05f, 0f));
            yield return new WaitForSeconds(1.5f);
            int hpBefore = _ph.Current;
            c.GetComponent<Health>().ApplyDamage(PlayerHit(99999f));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(hpBefore, _ph.Current, "Chưa nổ ngay");
            yield return new WaitForSeconds(0.8f);
            Assert.Less(_ph.Current, hpBefore, "Nổ Tung sau 1 s");
        }

        [UnityTest]
        public IEnumerator WaveSpawner_EliteRoom_OneElitePerWave()
        {
            var go = new GameObject("Room");
            var spawner = go.AddComponent<WaveSpawner>();
            var slime = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/ENM_Golem.asset");
            var waves = new List<Wave>
            {
                new() { DelayBefore = 0f, Entries = { new WaveEntry { Enemy = slime, Count = 2 } } },
                new() { DelayBefore = 0f, Entries = { new WaveEntry { Enemy = slime, Count = 2 } } },
            };
            var point = new GameObject("P").transform;
            point.position = new Vector3(5f, 0f, 5f);
            spawner.Configure(waves, 42, new[] { point }, null, new Vector3(30f, 4f, 30f));
            spawner.ConfigureElites(true, -1, 42);
            spawner.Begin();
            yield return null;
            yield return null;
            Assert.AreEqual(1, spawner.ElitesSpawned);
            Assert.AreEqual(1, System.Linq.Enumerable.Count(spawner.Alive, b => b.GetComponent<EliteModifier>() != null));
            foreach (EnemyBrain b in new List<EnemyBrain>(spawner.Alive)) b.Health.ApplyDamage(PlayerHit(99999f));
            float until = Time.time + 3f;
            while (spawner.ElitesSpawned < 2 && Time.time < until) yield return null;
            Assert.AreEqual(2, spawner.ElitesSpawned, "Đợt 2 cũng có 1 tinh anh");
            Object.Destroy(go);
            Object.Destroy(point.gameObject);
        }

        [UnityTest]
        public IEnumerator MainMenu_ChooseEmptySlot_CreatesSave_EntersVillage()
        {
            string dir = Path.Combine(Path.GetTempPath(), "mh_menu_" + System.Guid.NewGuid().ToString("N"));
            MainMenuController.DirectoryOverride = dir;
            try
            {
                SceneManager.LoadScene("MainMenu");
                yield return null;
                yield return null;
                var menu = Object.FindFirstObjectByType<MainMenuController>();
                Assert.IsNotNull(menu);
                var panel = Object.FindFirstObjectByType<MushroomHollow.UI.Rewards.RewardChoicePanel>();
                Assert.IsTrue(panel != null && panel.IsOpen, "Mở bảng chọn khe ngay");
                Assert.AreEqual("Trống", MainMenuController.SlotCard(new SaveService(3, dir).Peek()).Tag);

                EventBus.Publish(new MushroomHollow.Gameplay.Interaction.ChoiceClosed(menu)); // đóng bảng khe (nhả khóa input)
                menu.StartSlot(3);
                Assert.IsTrue(File.Exists(Path.Combine(dir, "slot3.json")), "Chọn khe trống thì tạo file lưu");
                float until = Time.realtimeSinceStartup + 20f;
                while (SceneManager.GetActiveScene().name != "Village" && Time.realtimeSinceStartup < until) yield return null;
                Assert.AreEqual("Village", SceneManager.GetActiveScene().name);
                Assert.AreEqual(GameState.Hub, GameManager.Instance.State);
                MetaProgress.Data.Spores = 55;
                MetaProgress.Save();
                Assert.AreEqual(55, new SaveService(3, dir).Load().Spores, "Tiến trình ghi vào đúng khe đã chọn");
                Assert.AreEqual(0, new SaveService(1, dir).Peek().Exists ? 1 : 0, "Khe khác không bị đụng");
            }
            finally
            {
                // Dọn: về scene trống để làng (nhân vật, NPC) không ảnh hưởng test sau.
                Scene empty = SceneManager.CreateScene("AlphaTestEmpty_" + Time.frameCount);
                SceneManager.SetActiveScene(empty);
                for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                {
                    Scene sc = SceneManager.GetSceneAt(i);
                    if (sc != empty && sc.isLoaded && (sc.name == "Village" || sc.name == "MainMenu")) SceneManager.UnloadSceneAsync(sc);
                }
                MainMenuController.DirectoryOverride = null;
                MetaProgress.UseStore(new MemoryMetaStore());
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            yield return null;
            yield return null;
            Assert.IsFalse(InputGate.GameplayBlocked, "Không để kẹt khóa input");
        }
    }
}
#endif
