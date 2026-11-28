using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>Phép toán thuần cho điều khiển góc nhìn isometric. Không phụ thuộc MonoBehaviour nên test được.</summary>
    public static class IsoInputMath
    {
        /// <summary>
        /// Xoay hướng nhập (x = phải, y = lên) theo góc yaw của camera, để "lên" trên phím
        /// là "lên" trên màn hình (TDD mục 4). Kết quả là hướng (x, z) trong thế giới.
        /// </summary>
        public static Vector2 CameraRelative(Vector2 input, float cameraYawDegrees)
        {
            float rad = cameraYawDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);
            // world = right * x + forward * y; forward = (sin, cos), right = (cos, -sin)
            return new Vector2(input.x * cos + input.y * sin, -input.x * sin + input.y * cos);
        }

        /// <summary>Hướng (x, z) chuẩn hóa từ <paramref name="from"/> tới <paramref name="to"/>; trả về false nếu quá gần.</summary>
        public static bool TryFlatDirection(Vector3 from, Vector3 to, out Vector2 direction)
        {
            var d = new Vector2(to.x - from.x, to.z - from.z);
            float sqr = d.sqrMagnitude;
            if (sqr < 0.0001f)
            {
                direction = default;
                return false;
            }
            direction = d / Mathf.Sqrt(sqr);
            return true;
        }
    }

    public static class MovementMath
    {
        /// <summary>
        /// Tăng/giảm tốc đều: từ 0 lên <paramref name="maxSpeed"/> (và ngược lại) mất đúng
        /// <paramref name="accelerationTime"/> giây (TDD mục 4: 0,08 s). Không vượt quá vận tốc đích.
        /// </summary>
        public static Vector3 StepVelocity(Vector3 current, Vector3 target, float maxSpeed, float accelerationTime, float deltaTime)
        {
            if (accelerationTime <= 0f) return target;
            float maxDelta = maxSpeed / accelerationTime * deltaTime;
            return Vector3.MoveTowards(current, target, maxDelta);
        }
    }
}
