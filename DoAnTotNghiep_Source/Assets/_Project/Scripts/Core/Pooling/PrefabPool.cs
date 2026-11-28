using UnityEngine;
using UnityEngine.Pool;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Pool cho một prefab, bọc <see cref="ObjectPool{T}"/> của Unity (TDD mục 9).
    /// Object nằm trong pool thì bị tắt và làm con của <see cref="Root"/>.
    /// </summary>
    public sealed class PrefabPool
    {
        private readonly GameObject _prefab;
        private readonly ObjectPool<PooledObject> _pool;

        public Transform Root { get; }
        public GameObject Prefab => _prefab;
        public int CountActive => _pool.CountActive;
        public int CountInactive => _pool.CountInactive;

        /// <summary>Tổng số lần phải Instantiate (dùng để kiểm tra "không Instantiate khi chiến đấu").</summary>
        public int CreatedCount { get; private set; }

        public PrefabPool(GameObject prefab, Transform root, int defaultCapacity = 16, int maxSize = 512)
        {
            _prefab = prefab;
            Root = root;
            _pool = new ObjectPool<PooledObject>(
                createFunc: Create,
                actionOnGet: null,           // bật object do Spawn() làm, sau khi đã đặt vị trí
                actionOnRelease: OnRelease,
                actionOnDestroy: OnDestroyItem,
                collectionCheck: false,      // tự kiểm tra bằng PooledObject.IsInPool, rẻ hơn
                defaultCapacity: defaultCapacity,
                maxSize: maxSize);
        }

        public GameObject Spawn(Vector3 position, Quaternion rotation, Transform parent = null)
        {
            PooledObject item = _pool.Get();
            if (item == null) // object đã bị hủy từ bên ngoài (ví dụ đổi scene) → bỏ qua, tạo cái mới
            {
                item = Create();
            }

            Transform t = item.transform;
            if (parent != null) t.SetParent(parent, false);
            t.SetPositionAndRotation(position, rotation);

            item.IsInPool = false;
            item.gameObject.SetActive(true);
            item.NotifySpawned();
            return item.gameObject;
        }

        public void Release(PooledObject item)
        {
            if (item == null || item.IsInPool) return;
            _pool.Release(item);
        }

        /// <summary>Tạo sẵn <paramref name="count"/> object (gọi lúc nạp màn, không gọi khi chiến đấu).</summary>
        public void Prewarm(int count)
        {
            int toCreate = count - _pool.CountInactive;
            if (toCreate <= 0) return;
            var temp = new PooledObject[toCreate];
            for (int i = 0; i < toCreate; i++) temp[i] = _pool.Get();
            for (int i = 0; i < toCreate; i++) _pool.Release(temp[i]);
        }

        public void Clear() => _pool.Clear();

        private PooledObject Create()
        {
            GameObject go = Object.Instantiate(_prefab, Root);
            go.SetActive(false);
            if (!go.TryGetComponent(out PooledObject item)) item = go.AddComponent<PooledObject>();
            item.Owner = this;
            item.IsInPool = true;
            CreatedCount++;
            return item;
        }

        private void OnRelease(PooledObject item)
        {
            if (item == null) return;
            if (!item.IsInPool) item.NotifyDespawned(); // object tạo sẵn (Prewarm) chưa từng Spawn thì không báo
            item.IsInPool = true;
            item.gameObject.SetActive(false);
            if (item.transform.parent != Root) item.transform.SetParent(Root, false);
        }

        private static void OnDestroyItem(PooledObject item)
        {
            if (item != null) PoolUtility.DestroySafe(item.gameObject);
        }
    }

    internal static class PoolUtility
    {
        /// <summary>Destroy trong Play Mode, DestroyImmediate trong Edit Mode (test EditMode).</summary>
        public static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
