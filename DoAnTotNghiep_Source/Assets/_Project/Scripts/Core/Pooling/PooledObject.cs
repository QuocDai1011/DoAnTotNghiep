using UnityEngine;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Gắn tự động lên mọi object do <see cref="PoolService"/> tạo ra; nhớ pool chủ để tự trả về.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")] // không cho thêm bằng tay
    public sealed class PooledObject : MonoBehaviour
    {
        private IPoolable[] _poolables;

        internal PrefabPool Owner { get; set; }

        /// <summary>Prefab gốc của object (co-op T18: gửi "loại đạn" cho máy khác dựng lại hình ảnh).</summary>
        public GameObject SourcePrefab => Owner != null ? Owner.Prefab : null;

        /// <summary>True khi object đang nằm trong pool (đã trả về, đang tắt).</summary>
        public bool IsInPool { get; internal set; }

        /// <summary>Trả object về pool. Gọi nhiều lần cũng an toàn.</summary>
        public void Release()
        {
            if (IsInPool) return;
            if (Owner == null)
            {
                PoolUtility.DestroySafe(gameObject);
                return;
            }
            Owner.Release(this);
        }

        internal void NotifySpawned()
        {
            _poolables ??= GetComponentsInChildren<IPoolable>(true);
            for (int i = 0; i < _poolables.Length; i++) _poolables[i].OnSpawned();
        }

        internal void NotifyDespawned()
        {
            _poolables ??= GetComponentsInChildren<IPoolable>(true);
            for (int i = 0; i < _poolables.Length; i++) _poolables[i].OnDespawned();
        }
    }
}
