using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Điểm truy cập chung cho mọi pool: đạn, quái, số sát thương, hiệu ứng, vật phẩm rơi.
    /// Quy tắc dự án: KHÔNG gọi Instantiate/Destroy trong lúc chiến đấu, dùng Spawn/Release.
    ///
    /// Pool gắn với scene đang chạy: root "[Pools]" nằm trong scene hiện tại, nên khi đổi scene
    /// mọi object bị hủy theo và pool tự làm mới ở lần Spawn kế tiếp.
    /// </summary>
    public static class PoolService
    {
        private static readonly Dictionary<GameObject, PrefabPool> s_pools = new();
        private static Transform s_root;

        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
            => GetPool(prefab).Spawn(position, rotation, parent);

        public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
            => GetPool(prefab.gameObject).Spawn(position, rotation, parent).GetComponent<T>();

        /// <summary>Trả object về pool; object không thuộc pool nào thì bị hủy.</summary>
        public static void Release(GameObject instance)
        {
            if (instance == null) return;
            if (instance.TryGetComponent(out PooledObject item)) item.Release();
            else PoolUtility.DestroySafe(instance);
        }

        public static void Prewarm(GameObject prefab, int count) => GetPool(prefab).Prewarm(count);

        /// <summary>Lấy pool của prefab, tạo mới nếu chưa có.</summary>
        public static PrefabPool GetPool(GameObject prefab, int defaultCapacity = 16, int maxSize = 512)
        {
            EnsureRoot();
            if (!s_pools.TryGetValue(prefab, out PrefabPool pool))
            {
                var poolRoot = new GameObject($"Pool_{prefab.name}").transform;
                poolRoot.SetParent(s_root, false);
                pool = new PrefabPool(prefab, poolRoot, defaultCapacity, maxSize);
                s_pools.Add(prefab, pool);
            }
            return pool;
        }

        /// <summary>Hủy toàn bộ pool và object trong đó.</summary>
        public static void ClearAll()
        {
            foreach (var pool in s_pools.Values) pool.Clear();
            s_pools.Clear();
            if (s_root != null) PoolUtility.DestroySafe(s_root.gameObject);
            s_root = null;
        }

        private static void EnsureRoot()
        {
            if (s_root != null) return;
            // Root cũ đã bị hủy cùng scene → các pool cũ chỉ còn tham chiếu rỗng, bỏ đi.
            s_pools.Clear();
            s_root = new GameObject("[Pools]").transform;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode()
        {
            s_pools.Clear();
            s_root = null;
        }
    }
}
