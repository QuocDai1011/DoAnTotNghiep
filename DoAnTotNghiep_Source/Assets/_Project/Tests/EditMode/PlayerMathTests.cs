using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Player;
using NUnit.Framework;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    public class IsoInputMathTests
    {
        private const float Eps = 1e-4f;

        [Test]
        public void YawZero_IsIdentity()
        {
            Vector2 r = IsoInputMath.CameraRelative(new Vector2(0.3f, 0.8f), 0f);
            Assert.AreEqual(0.3f, r.x, Eps);
            Assert.AreEqual(0.8f, r.y, Eps);
        }

        [Test]
        public void Yaw45_UpMapsToScreenUpDiagonal()
        {
            // Camera xoay 45°: "lên" trên phím phải đi về phía +x +z của thế giới.
            Vector2 r = IsoInputMath.CameraRelative(Vector2.up, 45f);
            Assert.AreEqual(0.70710f, r.x, Eps);
            Assert.AreEqual(0.70710f, r.y, Eps);
        }

        [Test]
        public void Yaw45_RightMapsToScreenRightDiagonal()
        {
            Vector2 r = IsoInputMath.CameraRelative(Vector2.right, 45f);
            Assert.AreEqual(0.70710f, r.x, Eps);
            Assert.AreEqual(-0.70710f, r.y, Eps);
        }

        [Test]
        public void Rotation_PreservesMagnitude()
        {
            var input = new Vector2(0.6f, -0.5f);
            Assert.AreEqual(input.magnitude, IsoInputMath.CameraRelative(input, 137f).magnitude, Eps);
        }

        [Test]
        public void TryFlatDirection_IgnoresHeight_AndRejectsTinyDistance()
        {
            Assert.IsTrue(IsoInputMath.TryFlatDirection(Vector3.zero, new Vector3(3f, 10f, 0f), out Vector2 d));
            Assert.AreEqual(Vector2.right, d);
            Assert.IsFalse(IsoInputMath.TryFlatDirection(Vector3.zero, new Vector3(0.001f, 5f, 0f), out _));
        }
    }

    public class MovementMathTests
    {
        [Test]
        public void ReachesFullSpeed_InAccelerationTime()
        {
            Vector3 v = Vector3.zero;
            var target = new Vector3(5f, 0f, 0f);
            const float dt = 0.01f;
            for (int i = 0; i < 8; i++) v = MovementMath.StepVelocity(v, target, 5f, 0.08f, dt); // 0,08 s
            Assert.AreEqual(5f, v.x, 1e-3f);
        }

        [Test]
        public void IsHalfwayAtHalfTime_AndNeverOvershoots()
        {
            Vector3 v = MovementMath.StepVelocity(Vector3.zero, new Vector3(5f, 0f, 0f), 5f, 0.08f, 0.04f);
            Assert.AreEqual(2.5f, v.x, 1e-3f);
            v = MovementMath.StepVelocity(v, new Vector3(5f, 0f, 0f), 5f, 0.08f, 1f);
            Assert.AreEqual(5f, v.x, 1e-5f);
        }

        [Test]
        public void ZeroAccelerationTime_SnapsToTarget()
        {
            Vector3 v = MovementMath.StepVelocity(Vector3.zero, Vector3.forward * 6f, 6f, 0f, 0.016f);
            Assert.AreEqual(Vector3.forward * 6f, v);
        }
    }

    public class ChargeCooldownTests
    {
        [Test]
        public void StartsFull_AndConsumes()
        {
            var c = new ChargeCooldown(3f);
            Assert.IsTrue(c.IsReady);
            Assert.IsTrue(c.TryConsume());
            Assert.IsFalse(c.TryConsume());
            Assert.AreEqual(0, c.Charges);
        }

        [Test]
        public void RechargesAfterCooldown()
        {
            var c = new ChargeCooldown(3f);
            c.TryConsume();
            c.Tick(2.9f);
            Assert.IsFalse(c.IsReady);
            Assert.AreEqual(0.1f, c.RemainingTime, 1e-4f);
            c.Tick(0.2f);
            Assert.IsTrue(c.IsReady);
            Assert.AreEqual(1f, c.Progress01);
        }

        [Test]
        public void MultipleCharges_RechargeOneAtATime()
        {
            var c = new ChargeCooldown(2f, maxCharges: 2);
            c.TryConsume();
            c.TryConsume();
            c.Tick(2.5f);
            Assert.AreEqual(1, c.Charges);
            c.Tick(1.5f);
            Assert.AreEqual(2, c.Charges);
            c.Tick(10f);
            Assert.AreEqual(2, c.Charges); // không vượt tối đa
        }

        [Test]
        public void LargeTick_RefillsSeveralCharges()
        {
            var c = new ChargeCooldown(1f, maxCharges: 3);
            c.TryConsume(); c.TryConsume(); c.TryConsume();
            c.Tick(2.5f);
            Assert.AreEqual(2, c.Charges);
        }

        [Test]
        public void SetMaxCharges_GrantsNewChargeImmediately()
        {
            var c = new ChargeCooldown(3f);
            c.TryConsume();
            c.SetMaxCharges(2); // nâng cấp Thợ Rèn
            Assert.AreEqual(2, c.MaxCharges);
            Assert.AreEqual(1, c.Charges);
        }
    }
}
