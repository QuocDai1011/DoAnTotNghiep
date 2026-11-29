using MushroomHollow.Core;
using MushroomHollow.Gameplay;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Dấu ping (chuột giữa, Lộ trình T18): vòng + cột màu của người ping, nảy nhẹ rồi tự biến mất sau vài giây.
    /// Prefab nằm trong GameDatabase (PF_Net_PingMarker), lấy từ pool.
    /// </summary>
    public sealed class PingMarker : MonoBehaviour, IPoolable
    {
        public const float Lifetime = 3f;

        [SerializeField] private Transform _bob;

        private static MaterialPropertyBlock s_mpb; // tạo khi dùng: không được tạo trong khởi tạo tĩnh của MonoBehaviour
        private float _until;
        private Vector3 _bobBase;

        public static PingMarker Show(Vector3 point, Color color)
        {
            GameDatabase db = GameDatabase.Instance;
            if (db == null || db.PingMarker == null) return null;
            PingMarker m = PoolService.Spawn(db.PingMarker, point + Vector3.up * 0.03f, Quaternion.identity).GetComponent<PingMarker>();
            if (m == null) return null;
            (s_mpb ??= new MaterialPropertyBlock()).SetColor("_BaseColor", color);
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(s_mpb);
            m._until = Time.time + Lifetime;
            return m;
        }

        private void Awake()
        {
            if (_bob == null && transform.childCount > 1) _bob = transform.GetChild(1);
            if (_bob != null) _bobBase = _bob.localPosition;
        }

        private void Update()
        {
            if (_bob != null) _bob.localPosition = _bobBase + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 0.35f);
            float left = _until - Time.time;
            transform.localScale = Vector3.one * Mathf.Clamp01(left * 3f);
            if (left <= 0f) PoolService.Release(gameObject);
        }

        void IPoolable.OnSpawned() { transform.localScale = Vector3.one; }
        void IPoolable.OnDespawned() { }
    }
}
