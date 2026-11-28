using Unity.Cinemachine;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Rung camera bằng Cinemachine Impulse (GDD mục 10: cường độ theo sát thương).
    /// Camera cần extension CinemachineImpulseListener (IsoCameraRig tự thêm).
    /// Người chơi tắt được trong Cài đặt qua <see cref="Enabled"/>.
    /// </summary>
    public static class CameraShake
    {
        public static bool Enabled { get; set; } = true;

        /// <summary>Hệ số chung, chỉnh nhanh độ rung toàn game.</summary>
        public static float GlobalScale { get; set; } = 1f;

        private static CinemachineImpulseSource s_source;

        /// <param name="force">0,1 = rất nhẹ · 0,3 = đòn thường · 0,6 = đòn mạnh/boss.</param>
        public static void Shake(float force)
        {
            if (!Enabled || force <= 0f) return;
            EnsureSource();
            // Hướng rung ngẫu nhiên chỉ là hiệu ứng hình ảnh, không ảnh hưởng gameplay → được dùng UnityEngine.Random.
            Vector2 dir = Random.insideUnitCircle.normalized;
            if (dir == Vector2.zero) dir = Vector2.right;
            s_source.GenerateImpulseWithVelocity(new Vector3(dir.x, dir.y, 0f) * (force * GlobalScale));
        }

        /// <summary>Quy đổi sát thương ra lực rung: đòn 18 → ~0,25, đòn 50+ → tối đa 0,6.</summary>
        public static float ForceFromDamage(int damage) => Mathf.Clamp(0.1f + damage * 0.008f, 0.1f, 0.6f);

        private static void EnsureSource()
        {
            if (s_source != null) return;
            var go = new GameObject("[CameraShake]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            s_source = go.AddComponent<CinemachineImpulseSource>();
            CinemachineImpulseDefinition def = s_source.ImpulseDefinition;
            def.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform; // mọi camera rung như nhau, không phụ thuộc khoảng cách
            def.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            def.ImpulseDuration = 0.15f;
            s_source.ImpulseDefinition = def;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode()
        {
            s_source = null;
            Enabled = true;
            GlobalScale = 1f;
        }
    }
}
