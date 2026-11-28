using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Vòng đỏ báo trước chỗ đòn sẽ rơi xuống (GDD mục 5: mỗi đòn đặc trưng được báo trước rõ ràng).
    /// Vòng ngoài cố định cho biết vùng nguy hiểm, đĩa trong lớn dần từ 0 tới đầy = lúc đòn chạm đất.
    /// </summary>
    public sealed class GroundTelegraph : MonoBehaviour, IPoolable
    {
        [SerializeField] private GroundDisc _area;
        [SerializeField] private GroundDisc _fill;
        [SerializeField] private float _heightOffset = 0.03f;

        private float _radius = 1f;

        public static GroundTelegraph Spawn(GameObject prefab, Vector3 position, float radius)
        {
            if (prefab == null) return null;
            var t = PoolService.Spawn(prefab, position, Quaternion.identity).GetComponent<GroundTelegraph>();
            t.Show(position, radius, 0f);
            return t;
        }

        public void Show(Vector3 position, float radius, float fill01)
        {
            transform.position = position + Vector3.up * _heightOffset;
            _radius = radius;
            if (_area != null) _area.SetRadius(radius);
            if (_fill != null)
            {
                _fill.SetRadius(Mathf.Max(0.01f, radius * Mathf.Clamp01(fill01)));
                _fill.transform.localPosition = Vector3.up * 0.005f; // tránh z-fighting với vòng ngoài
            }
        }

        public void SetFill(float fill01) => Show(transform.position - Vector3.up * _heightOffset, _radius, fill01);

        public void Hide() => PoolService.Release(gameObject);

        void IPoolable.OnSpawned() { }
        void IPoolable.OnDespawned() { }
    }
}
