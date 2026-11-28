using System.Collections;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    public class PlayerControllerTests
    {
        /// <summary>Nguồn input do test điều khiển.</summary>
        private sealed class ScriptedInput : MonoBehaviour, IPlayerInputSource
        {
            public PlayerInputData Data;
            public PlayerInputData Current => Data;
        }

        private GameObject _ground;
        private GameObject _player;
        private ScriptedInput _input;
        private PlayerController _controller;
        private DashAbility _dash;
        private Invulnerability _invulnerability;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);

            _player = new GameObject("TestPlayer");
            _player.transform.position = new Vector3(0f, 0.1f, 0f);
            var cc = _player.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.4f;
            _input = _player.AddComponent<ScriptedInput>(); // thêm trước để PlayerController tìm thấy trong Awake
            _invulnerability = _player.AddComponent<Invulnerability>();
            _controller = _player.AddComponent<PlayerController>();
            _dash = _player.AddComponent<DashAbility>();
            yield return null;
            yield return new WaitForSeconds(0.2f); // chạm đất
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_ground);
            yield return null;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        [UnityTest]
        public IEnumerator Move_TravelsAtMoveSpeed()
        {
            Vector3 start = _player.transform.position;
            _input.Data.Move = Vector2.right;
            yield return new WaitForSeconds(1f);
            _input.Data.Move = Vector2.zero;

            // 5 m/s trong ~1 s, trừ ~0,04 s mất do tăng tốc; sai số do bước khung hình.
            Assert.That(FlatDistance(start, _player.transform.position), Is.InRange(4.4f, 5.4f));
            Assert.Greater(_player.transform.position.x, start.x);
        }

        [UnityTest]
        public IEnumerator FacesAimDirection()
        {
            _input.Data.AimDirection = new Vector2(-1f, 0f);
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Angle(_player.transform.forward, Vector3.left), Is.LessThan(2f));
        }

        [UnityTest]
        public IEnumerator Dash_MovesAboutFiveMeters_WithInvulnerability()
        {
            Vector3 start = _player.transform.position;
            _input.Data.Move = Vector2.up; // lướt theo hướng đang chạy (+z)
            _input.Data.Pressed = PlayerButtons.Dash;
            yield return null;
            _input.Data.Pressed = PlayerButtons.None;
            _input.Data.Move = Vector2.zero;

            Assert.IsTrue(_controller.IsDashing);
            Assert.IsTrue(_invulnerability.IsInvulnerable, "Lướt phải có 0,2 s bất tử.");

            yield return new WaitForSeconds(0.35f);
            Assert.IsFalse(_controller.IsDashing);
            Assert.IsFalse(_invulnerability.IsInvulnerable);

            // ~5 m lướt + một đoạn trượt nhỏ khi giảm tốc.
            Assert.That(FlatDistance(start, _player.transform.position), Is.InRange(4.8f, 5.8f));
            Assert.Greater(_player.transform.position.z, start.z);
        }

        [UnityTest]
        public IEnumerator Dash_RespectsCooldown()
        {
            Assert.IsTrue(_dash.TryDash());
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(_dash.TryDash(), "Hồi chiêu 3 s: không lướt lại ngay được.");
            Assert.AreEqual(0, _dash.Charges.Charges);
        }

        [UnityTest]
        public IEnumerator MovementLocked_StopsMovement()
        {
            _controller.MovementLocked = true;
            Vector3 start = _player.transform.position;
            _input.Data.Move = Vector2.right;
            yield return new WaitForSeconds(0.3f);
            Assert.Less(FlatDistance(start, _player.transform.position), 0.01f);
        }
    }
}
