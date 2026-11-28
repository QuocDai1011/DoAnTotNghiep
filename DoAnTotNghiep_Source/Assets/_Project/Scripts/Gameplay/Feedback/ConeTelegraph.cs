using System.Collections.Generic;
using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Báo trước đòn hình nón trên mặt sàn (sóng chấn của Golem Đá Nhỏ, cú cắn của Nhện Pha Lê).
    /// Giống <see cref="GroundTelegraph"/>: hình quạt ngoài cố định = vùng nguy hiểm, hình quạt trong lớn dần tới đầy = lúc đòn đánh.
    /// Lưới hình quạt tạo bằng code, dùng chung theo góc.
    /// </summary>
    public sealed class ConeTelegraph : MonoBehaviour, IPoolable
    {
        private static readonly Dictionary<int, Mesh> s_meshes = new();

        [SerializeField] private GroundDisc _area;
        [SerializeField] private GroundDisc _fill;
        [SerializeField] private float _heightOffset = 0.03f;

        public static ConeTelegraph Spawn(GameObject prefab, Vector3 position, Vector3 forward, float radius, float angle)
        {
            if (prefab == null) return null;
            var t = PoolService.Spawn(prefab, position, Quaternion.identity).GetComponent<ConeTelegraph>();
            t.Show(position, forward, radius, angle, 0f);
            return t;
        }

        public void Show(Vector3 position, Vector3 forward, float radius, float angle, float fill01)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            transform.SetPositionAndRotation(position + Vector3.up * _heightOffset, Quaternion.LookRotation(forward));
            Mesh mesh = SectorMesh(angle);
            Apply(_area, mesh, radius, 0f);
            Apply(_fill, mesh, Mathf.Max(0.01f, radius * Mathf.Clamp01(fill01)), 0.005f);
        }

        public void Hide() => PoolService.Release(gameObject);

        private static void Apply(GroundDisc disc, Mesh mesh, float radius, float lift)
        {
            if (disc == null) return;
            if (disc.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != mesh) mf.sharedMesh = mesh;
            disc.SetRadius(radius);
            disc.transform.localPosition = Vector3.up * lift;
        }

        /// <summary>Hình quạt bán kính 1, mở <paramref name="angleDeg"/> độ quanh trục +Z.</summary>
        public static Mesh SectorMesh(float angleDeg)
        {
            int key = Mathf.Clamp(Mathf.RoundToInt(angleDeg), 1, 360);
            if (s_meshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            int segments = Mathf.Max(4, key / 6);
            var v = new Vector3[segments + 2];
            var t = new int[segments * 3];
            v[0] = Vector3.zero;
            float half = key * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(-half, half, i / (float)segments);
                v[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
            for (int i = 0; i < segments; i++)
            {
                t[i * 3] = 0;
                t[i * 3 + 1] = i + 1;
                t[i * 3 + 2] = i + 2;
            }
            var mesh = new Mesh { name = "GroundSector_" + key, vertices = v, triangles = t };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_meshes[key] = mesh;
            return mesh;
        }

        /// <summary>Điểm có nằm trong hình nón (mặt phẳng ngang) không.</summary>
        public static bool InCone(Vector3 origin, Vector3 forward, float radius, float angleDeg, Vector3 point, float bodyRadius = 0.4f)
        {
            Vector3 d = point - origin;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > radius + bodyRadius) return false;
            if (dist < 0.5f) return true;
            forward.y = 0f;
            return Vector3.Angle(forward, d) <= angleDeg * 0.5f + Mathf.Rad2Deg * Mathf.Atan2(bodyRadius, dist);
        }

        void IPoolable.OnSpawned() { }
        void IPoolable.OnDespawned() { }
    }
}
