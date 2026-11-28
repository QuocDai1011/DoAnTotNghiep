#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Abilities.Archer;
using MushroomHollow.Gameplay.Abilities.Mage;
using MushroomHollow.Gameplay.Abilities.Swordsman;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Player.Attacks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>T7: AbilitySystem, 3 lớp (mỗi lớp đủ 4 hành động), năng lượng, khiên, hiệu ứng trạng thái.</summary>
    public class AbilityPlayTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string DummyPrefab = "Assets/_Project/Prefabs/Enemies/PF_Enemy_TrainingDummy.prefab";
        private const string ClassDir = "Assets/_Project/Data/Classes/";

        private sealed class ScriptedInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
            private int _pressFrame = -1;

            // Coroutine của test chạy SAU Update: nút "vừa bấm" phải sống tới hết khung hình kế tiếp.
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
                Data.Released = PlayerButtons.None;
            }
        }

        private GameObject _ground, _player, _dummy;
        private ScriptedInput _input;
        private PlayerClass _class;
        private AbilityRunner _runner;
        private Health _dummyHealth;

        private static ClassDefinition Cls(string name) => AssetDatabase.LoadAssetAtPath<ClassDefinition>(ClassDir + name + ".asset");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MushroomHollow.Gameplay.Enemies.AttackTokens.Clear();
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.layer = PhysicsLayers.Environment;
            _ground.transform.localScale = new Vector3(40f, 1f, 40f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);

            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _input = _player.AddComponent<ScriptedInput>();
            _input.Data.AimDirection = Vector2.up;
            _input.Data.AimPoint = new Vector3(0f, 0f, 3f);
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(_input);
            _class = _player.GetComponent<PlayerClass>();
            _runner = _player.GetComponent<AbilityRunner>();

            _dummy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefab), new Vector3(0f, 0f, 1.8f), Quaternion.Euler(0f, 180f, 0f));
            _dummy.AddComponent<StatusEffectHandler>();
            _dummyHealth = _dummy.GetComponent<Health>();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Object.Destroy(_player);
            Object.Destroy(_dummy);
            Object.Destroy(_ground);
            PoolService.ClearAll();
            yield return null;
        }

        private IEnumerator Press(PlayerButtons b)
        {
            _input.Press(b);
            yield return null; // khung hình kế tiếp: AbilityRunner đọc nút và kích hoạt
        }

        private void Release(PlayerButtons b) => _input.Data.Held &= ~b;

        private IEnumerator HoldAttack(float seconds)
        {
            _input.Data.Held |= PlayerButtons.Attack;
            yield return new WaitForSeconds(seconds);
            _input.Data.Held &= ~PlayerButtons.Attack;
        }

        // ---------------- Lớp ----------------

        [UnityTest]
        public IEnumerator Swordsman_AllFourActions()
        {
            Assert.AreEqual("class.swordsman", _class.Current.Id);
            var started = new List<AbilityDefinition>();
            _runner.AbilityStarted += a => started.Add(a);
            var energy = _player.GetComponent<PlayerEnergy>();

            // 1) Chém combo: trúng hình nộm và tích Nộ.
            yield return HoldAttack(1.3f);
            Assert.Less(_dummyHealth.Current, _dummyHealth.Max, "Chém phải trúng");
            Assert.Greater(energy.Current, 0f, "Chém trúng phải tích Nộ");
            yield return new WaitForSeconds(0.5f);

            // 2) Khiên Mũ Nấm (giữ chuột phải).
            yield return Press(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(_player.GetComponent<MushroomShield>().Raised, "Giữ chuột phải phải giơ khiên");
            Release(PlayerButtons.Skill);
            yield return null;
            yield return null;
            Assert.IsFalse(_player.GetComponent<MushroomShield>().Raised);

            // 3) Lao Tới: đi 5 m về phía hình nộm và làm choáng.
            Vector3 before = _player.transform.position;
            _input.Data.Move = Vector2.right; // lướt sang ngang, không đâm vào hình nộm
            yield return Press(PlayerButtons.Dash);
            _input.Data.Move = Vector2.zero;
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Vector3.Distance(before, _player.transform.position), 2f, "Lao Tới phải lướt");

            // 4) Đại Chấn: cần 100 Nộ.
            energy.Add(100f);
            int hp = _dummyHealth.Current;
            _player.GetComponent<PlayerController>().Teleport(_dummy.transform.position - new Vector3(0f, 0f, 1.2f));
            yield return null;
            yield return Press(PlayerButtons.Special);
            yield return new WaitForSeconds(0.8f);
            Assert.Less(_dummyHealth.Current, hp, "Đại Chấn phải gây sát thương");
            Assert.AreEqual(0f, energy.Current, 0.5f, "Đại Chấn tiêu 100 Nộ");

            CollectionAssert.IsSubsetOf(new[] { "ability.mushroom_shield", "ability.lunge", "ability.ground_slam" },
                started.ConvertAll(a => a.Id));
        }

        [UnityTest]
        public IEnumerator Archer_AllFourActions()
        {
            _class.Apply(Cls("CLS_Archer"));
            yield return null;
            Assert.AreEqual(95, _player.GetComponent<Health>().Max);
            Assert.IsTrue(_player.GetComponent<BowShooter>().enabled);
            Assert.IsFalse(_player.GetComponent<SwordCombo>().enabled);
            var energy = _player.GetComponent<PlayerEnergy>();
            Assert.AreEqual(EnergyType.Focus, energy.Type);

            _dummy.transform.position = new Vector3(0f, 0f, 6f);
            yield return null;

            // 1) Bắn tên: trúng, tích Tập Trung, có chuỗi.
            yield return HoldAttack(1.3f);
            yield return new WaitForSeconds(0.4f);
            Assert.Less(_dummyHealth.Current, _dummyHealth.Max, "Tên phải trúng");
            Assert.Greater(energy.Current, 0f);
            Assert.GreaterOrEqual(energy.Streak, 2, "Bắn trúng liên tiếp phải tăng chuỗi");

            // 2) Tên Xuyên: giữ < 0,8 s thì hủy, không hồi chiêu; giữ đủ thì bắn.
            yield return Press(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.3f);
            Release(PlayerButtons.Skill);
            yield return null;
            Assert.IsTrue(_runner.CooldownOf(AbilitySlot.Secondary).IsReady, "Thả sớm không tính hồi chiêu");
            int hp = _dummyHealth.Current;
            yield return Press(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.95f);
            Release(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.4f);
            Assert.Less(_dummyHealth.Current, hp, "Tên Xuyên phải trúng");
            Assert.IsFalse(_runner.CooldownOf(AbilitySlot.Secondary).IsReady, "Bắn rồi thì hồi chiêu 4 s");

            // 3) Nhảy Lùi: lùi khỏi hình nộm.
            float distBefore = Vector3.Distance(_player.transform.position, _dummy.transform.position);
            yield return Press(PlayerButtons.Dash);
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Vector3.Distance(_player.transform.position, _dummy.transform.position), distBefore + 2f, "Nhảy Lùi phải lùi ra xa");

            // 4) Mưa Tên lên hình nộm.
            energy.Add(100f);
            hp = _dummyHealth.Current;
            _input.Data.AimPoint = _dummy.transform.position;
            yield return Press(PlayerButtons.Special);
            yield return new WaitForSeconds(1.5f);
            Assert.Less(_dummyHealth.Current, hp, "Mưa Tên phải gây sát thương");
        }

        [UnityTest]
        public IEnumerator Mage_AllFourActions()
        {
            _class.Apply(Cls("CLS_Mage"));
            yield return null;
            var energy = _player.GetComponent<PlayerEnergy>();
            Assert.AreEqual(EnergyType.Mana, energy.Type);
            Assert.AreEqual(100f, energy.Current, 0.01f, "Mana bắt đầu đầy");
            Assert.IsTrue(_player.GetComponent<FireflyBeam>().enabled);

            _dummy.transform.position = new Vector3(1.2f, 0f, 6f); // lệch một chút: tia phải tự bám
            yield return null;

            // 1) Tia Đom Đóm.
            yield return HoldAttack(1.1f);
            Assert.Less(_dummyHealth.Current, _dummyHealth.Max, "Tia phải bám và trúng");

            // 2) Cầu Lửa: nổ + đốt cháy.
            float mana = energy.Current;
            _input.Data.AimPoint = _dummy.transform.position;
            yield return Press(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.9f);
            Assert.IsTrue(_dummy.GetComponent<StatusEffectHandler>().Has(StatusType.Burn), "Cầu Lửa phải đốt cháy");
            Assert.Less(energy.Current, mana, "Cầu Lửa tốn 25 Mana");

            // 3) Dịch Chuyển 6 m.
            Vector3 before = _player.transform.position;
            _input.Data.Move = Vector2.left;
            yield return Press(PlayerButtons.Dash);
            _input.Data.Move = Vector2.zero;
            yield return null;
            Assert.AreEqual(6f, Vector3.Distance(before, _player.transform.position), 0.6f, "Dịch Chuyển 6 m");

            // 4) Vòng Sáng Chữa Lành: hồi máu bản thân.
            var hp = _player.GetComponent<Health>();
            yield return new WaitForSeconds(0.3f); // hết 0,2 s bất tử của Dịch Chuyển
            hp.ApplyDamage(DamageInfo.Simple(40f, Team.Enemy));
            Assert.Less(hp.Current, hp.Max);
            int afterHit = hp.Current;
            energy.Add(100f);
            yield return Press(PlayerButtons.Special);
            yield return new WaitForSeconds(1.6f);
            Assert.Greater(hp.Current, afterHit, "Vòng Sáng phải hồi máu");
        }

        // ---------------- Quái thấp (lỗi: tên/tia bay qua đầu slime nhỏ) ----------------

        /// <summary>Mục tiêu có hurtbox giống Slime Mốc nhỏ (scale 0,6): tâm cao 0,24 m, bán kính 0,3 m.</summary>
        private Health MakeLowTarget(Vector3 position)
        {
            var go = new GameObject("LowTarget") { layer = PhysicsLayers.Enemy };
            go.transform.position = position;
            var h = go.AddComponent<Health>();
            h.Team = Team.Enemy;
            h.SetMaxHealth(500, true);
            var hb = new GameObject("Hurtbox") { layer = PhysicsLayers.EnemyHurtbox };
            hb.transform.SetParent(go.transform, false);
            var col = hb.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.24f, 0f);
            col.radius = 0.3f;
            hb.AddComponent<Hurtbox>();
            Object.Destroy(go, 30f);
            return h;
        }

        [UnityTest]
        public IEnumerator Archer_HitsSmallSlimeSizedEnemy()
        {
            _class.Apply(Cls("CLS_Archer"));
            _dummy.SetActive(false);
            Health low = MakeLowTarget(new Vector3(0f, 0f, 5f));
            yield return null;
            yield return HoldAttack(0.9f);
            yield return new WaitForSeconds(0.4f);
            Assert.Less(low.Current, low.Max, "Tên phải trúng quái thấp như slime nhỏ");
            Object.Destroy(low.gameObject);
        }

        [UnityTest]
        public IEnumerator Mage_HitsSmallSlimeSizedEnemy()
        {
            _class.Apply(Cls("CLS_Mage"));
            _dummy.SetActive(false);
            Health low = MakeLowTarget(new Vector3(0f, 0f, 5f));
            yield return null;
            yield return HoldAttack(0.9f);
            Assert.Less(low.Current, low.Max, "Tia Đom Đóm phải trúng quái thấp như slime nhỏ");

            // Cầu Lửa cũng phải nổ khi chạm quái thấp (không bay qua đầu).
            int hp = low.Current;
            _input.Data.AimPoint = new Vector3(0f, 0f, 9f); // ngắm xa hơn mục tiêu: chỉ trúng nếu chạm được
            yield return Press(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.8f);
            Assert.Less(low.Current, hp, "Cầu Lửa phải chạm và nổ trúng quái thấp");
            Object.Destroy(low.gameObject);
        }

        // ---------------- Khiên ----------------

        [UnityTest]
        public IEnumerator Shield_Blocks70Front_ParryBlocksAll_BackHitsFull()
        {
            var health = _player.GetComponent<Health>();
            var shield = _player.GetComponent<MushroomShield>();
            DamageInfo Front() { var d = DamageInfo.Simple(50f, Team.Enemy, _dummy); d.Direction = Vector3.back; return d; } // đánh từ phía trước (+z) vào
            DamageInfo Back() { var d = DamageInfo.Simple(50f, Team.Enemy, _dummy); d.Direction = Vector3.forward; return d; }

            yield return Press(PlayerButtons.Skill);
            // Trong 0,2 s đầu: đỡ đúng lúc.
            DamageResult parry = health.ApplyDamage(Front());
            Assert.IsTrue(parry.Parried, "Đỡ đúng lúc phải chặn 100%");
            Assert.AreEqual(1, shield.ParryCount);

            yield return new WaitForSeconds(0.3f);
            int hp = health.Current;
            DamageResult front = health.ApplyDamage(Front());
            int expected = DamageCalculator.Compute(Front(), health.Armor, 0.7f);
            Assert.AreEqual(expected, front.Amount, "Phía trước giảm 70%");
            Assert.Less(shield.Durability, shield.MaxDurability, "Khiên mất độ bền");

            DamageResult back = health.ApplyDamage(Back());
            Assert.AreEqual(DamageCalculator.Compute(Back(), health.Armor, 0f), back.Amount, "Sau lưng không được chặn");
            Release(PlayerButtons.Skill);
        }

        [UnityTest]
        public IEnumerator Shield_BreaksAfter60Blocked_ThenCooldown()
        {
            var health = _player.GetComponent<Health>();
            var shield = _player.GetComponent<MushroomShield>();
            _player.GetComponent<Invulnerability>().Clear();
            yield return Press(PlayerButtons.Skill);
            yield return new WaitForSeconds(0.3f);
            for (int i = 0; i < 10 && !shield.Broken; i++)
            {
                var d = DamageInfo.Simple(30f, Team.Enemy);
                d.Direction = Vector3.back;
                health.ApplyDamage(d);
            }
            Assert.IsTrue(shield.Broken, "Chặn đủ 60 thì khiên vỡ");
            yield return null;
            yield return null;
            Assert.IsFalse(_runner.CooldownOf(AbilitySlot.Secondary).IsReady, "Vỡ khiên → hồi chiêu 6 s");
            Release(PlayerButtons.Skill);
        }

        // ---------------- Hiệu ứng trạng thái ----------------

        [UnityTest]
        public IEnumerator Status_BurnPoisonSlow()
        {
            var st = _dummy.GetComponent<StatusEffectHandler>();
            int hp0 = _dummyHealth.Current;
            st.Apply(StatusType.Burn, 1f);
            yield return new WaitForSeconds(1.1f);
            Assert.AreEqual(hp0 - 8, _dummyHealth.Current, "Cháy: 4 sát thương mỗi 0,5 s trong 1 s = 8");
            Assert.IsFalse(st.Has(StatusType.Burn));

            for (int i = 0; i < 5; i++) st.Apply(StatusType.Poison, 4f);
            Assert.AreEqual(StatusEffectHandler.PoisonMaxStacks, st.StacksOf(StatusType.Poison), "Độc tối đa 3 tầng");
            Assert.AreEqual(4f, st.RemainingOf(StatusType.Poison), 0.05f);

            st.Apply(StatusType.Slow, 2f, null, 0.3f);
            st.Apply(StatusType.Slow, 2f, null, 0.6f);
            st.Apply(StatusType.Slow, 2f, null, 0.2f);
            Assert.AreEqual(0.4f, st.SpeedMultiplier, 0.001f, "Chậm lấy giá trị lớn nhất");
        }

        [UnityTest]
        public IEnumerator RootedBody_StandingStillRaisesArmor()
        {
            var health = _player.GetComponent<Health>();
            float baseArmor = health.Armor;
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(baseArmor + 0.2f, health.Armor, 0.001f, "Đứng yên 1 s: +20% giáp");
            _input.Data.Move = Vector2.up;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(baseArmor, health.Armor, 0.001f, "Di chuyển thì mất");
            _input.Data.Move = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator InputBuffer_PressDuringBusy_FiresWhenFree()
        {
            var energy = _player.GetComponent<PlayerEnergy>();
            energy.Add(100f);
            yield return Press(PlayerButtons.Special); // Đại Chấn ~0,65 s
            Assert.AreEqual("ability.ground_slam", _runner.Running?.Id);
            yield return new WaitForSeconds(0.55f);
            // Bấm khiên khi Đại Chấn sắp xong (trong 0,15 s cuối) → vẫn được tính.
            yield return Press(PlayerButtons.Skill);
            float until = Time.time + 0.3f;
            while (Time.time < until && _runner.Running?.Id != "ability.mushroom_shield") yield return null;
            Assert.AreEqual("ability.mushroom_shield", _runner.Running?.Id, "Hàng chờ nhập 0,15 s");
            Release(PlayerButtons.Skill);
        }
    }
}
#endif
