using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Hiệu ứng hạt dùng một lần (bụi bào tử khi quái xuất hiện / chết) lấy từ pool:
    /// phát lại mọi ParticleSystem con khi lấy ra, tự trả về pool sau <see cref="_lifetime"/> giây.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PooledVfx : MonoBehaviour, IPoolable
    {
        [SerializeField, Min(0.05f)] private float _lifetime = 1.2f;

        private ParticleSystem[] _systems;
        private float _releaseAt;

        public static void Play(GameObject prefab, Vector3 position)
        {
            if (prefab == null) return;
            PoolService.Spawn(prefab, position, Quaternion.identity);
        }

        private void Awake() => _systems = GetComponentsInChildren<ParticleSystem>(true);

        private void Start()
        {
            // Object đặt sẵn trong scene (không qua pool) vẫn tự chạy và tự hủy.
            if (_releaseAt <= 0f) ((IPoolable)this).OnSpawned();
        }

        private void Update()
        {
            if (Time.time >= _releaseAt) PoolService.Release(gameObject);
        }

        void IPoolable.OnSpawned()
        {
            _releaseAt = Time.time + _lifetime;
            for (int i = 0; i < _systems.Length; i++)
            {
                _systems[i].Clear(true);
                _systems[i].Play(true);
            }
        }

        void IPoolable.OnDespawned()
        {
            for (int i = 0; i < _systems.Length; i++) _systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
