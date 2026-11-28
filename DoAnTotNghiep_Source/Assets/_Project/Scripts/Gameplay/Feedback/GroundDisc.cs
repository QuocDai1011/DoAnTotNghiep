using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Hình tròn phẳng sát mặt đất (vòng báo trước đòn, vũng độc). Lưới tròn được tạo bằng code
    /// một lần và dùng chung, nên không cần texture. Màu đổi bằng MaterialPropertyBlock.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GroundDisc : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static Mesh s_mesh;

        [SerializeField] private Color _color = new(1f, 0.2f, 0.1f, 0.35f);

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;

        public static Mesh SharedMesh => s_mesh != null ? s_mesh : s_mesh = BuildMesh(40);

        private static Mesh s_ring;

        /// <summary>Vành khuyên bán kính ngoài 1, trong 0,85 (sóng chấn của boss).</summary>
        public static Mesh RingMesh => s_ring != null ? s_ring : s_ring = BuildRing(48, 0.85f);

        private static Mesh BuildRing(int segments, float inner)
        {
            var v = new Vector3[segments * 2];
            var t = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = dir * inner;
                v[i * 2 + 1] = dir;
                int n = (i + 1) % segments;
                int k = i * 6;
                t[k] = i * 2; t[k + 1] = n * 2; t[k + 2] = i * 2 + 1;
                t[k + 3] = i * 2 + 1; t[k + 4] = n * 2; t[k + 5] = n * 2 + 1;
            }
            var mesh = new Mesh { name = "GroundRing", vertices = v, triangles = t };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Awake()
        {
            GetComponent<MeshFilter>().sharedMesh = SharedMesh;
            _renderer = GetComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _block = new MaterialPropertyBlock();
            SetColor(_color);
        }

        /// <summary>Bán kính theo mét (lưới gốc có bán kính 1).</summary>
        public void SetRadius(float radius) => transform.localScale = new Vector3(radius, 1f, radius);

        public void SetColor(Color color)
        {
            if (_renderer == null) return;
            _block.SetColor(BaseColorId, color);
            _renderer.SetPropertyBlock(_block);
        }

        public Color BaseColor => _color;

        private static Mesh BuildMesh(int segments)
        {
            var vertices = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                vertices[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                uvs[i + 1] = new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i == segments - 1 ? 1 : i + 2;
                triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "GroundDisc", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
