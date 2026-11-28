#if UNITY_EDITOR
using System.Collections;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Player.Attacks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>
    /// Kiểm tra tích hợp trên prefab thật: Knight (PF_Player_Base) chém hình nộm xương.
    /// Bảo đảm model + Animator + combo + Hitbox phối hợp đúng, không có lỗi console.
    /// </summary>
    public class PrefabCombatTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/PF_Player_Base.prefab";
        private const string DummyPrefab = "Assets/_Project/Prefabs/Enemies/PF_Enemy_TrainingDummy.prefab";

        private sealed class ScriptedInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private GameObject _ground, _player, _dummy;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.localScale = new Vector3(40f, 1f, 40f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _dummy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefab), new Vector3(0f, 0f, 1.6f), Quaternion.Euler(0f, 180f, 0f));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_dummy);
            Object.Destroy(_ground);
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator KnightCombo_PlaysAttackAnimations_AndDamagesDummy()
        {
            var input = _player.AddComponent<ScriptedInput>();
            _player.GetComponent<LocalInputProvider>().enabled = false;
            _player.GetComponent<PlayerController>().SetInputSource(input);
            var combo = _player.GetComponent<SwordCombo>();
            var animator = _player.GetComponentInChildren<Animator>();
            var dummyHealth = _dummy.GetComponent<Health>();

            Assert.IsNotNull(animator, "Model Knight phải có Animator.");
            Assert.IsNotNull(animator.runtimeAnimatorController, "Animator phải có controller.");

            input.Data.AimDirection = Vector2.up; // nhìn về phía hình nộm (+z)
            input.Data.Held = PlayerButtons.Attack;

            bool sawAttack1 = false, sawAttack2 = false, sawAttack3 = false;
            float until = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < until)
            {
                AnimatorStateInfo s = animator.GetCurrentAnimatorStateInfo(0);
                sawAttack1 |= s.IsName("Attack1");
                sawAttack2 |= s.IsName("Attack2");
                sawAttack3 |= s.IsName("Attack3");
                yield return null;
            }
            input.Data.Held = PlayerButtons.None;

            Assert.IsTrue(sawAttack1 && sawAttack2 && sawAttack3, $"Phải phát đủ 3 animation chém (1:{sawAttack1} 2:{sawAttack2} 3:{sawAttack3}).");
            Assert.Less(dummyHealth.Current, dummyHealth.Max, "Hình nộm phải mất máu.");
            Assert.That(combo.CurrentStep, Is.InRange(0, 2));
        }

        [UnityTest]
        public IEnumerator Dummy_DiesAndRevives_WithAnimations()
        {
            var health = _dummy.GetComponent<Health>();
            var animator = _dummy.GetComponentInChildren<Animator>();
            health.ApplyDamage(DamageInfo.Simple(9999f, Team.Player));
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Death") || animator.GetNextAnimatorStateInfo(0).IsName("Death"));

            yield return new WaitForSeconds(1.5f); // TrainingDummy hồi sinh sau 1,5 s
            Assert.IsFalse(health.IsDead);
            Assert.AreEqual(health.Max, health.Current);
            AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(cur.IsName("Revive") || cur.IsName("Locomotion"));
        }
    }
}
#endif
