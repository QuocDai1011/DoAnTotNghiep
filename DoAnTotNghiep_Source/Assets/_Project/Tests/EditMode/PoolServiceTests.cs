using MushroomHollow.Core;
using NUnit.Framework;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    public class PoolServiceTests
    {
        private class CountingPoolable : MonoBehaviour, IPoolable
        {
            public int Spawned;
            public int Despawned;
            public void OnSpawned() => Spawned++;
            public void OnDespawned() => Despawned++;
        }

        private GameObject _prefab;

        [SetUp]
        public void SetUp()
        {
            PoolService.ClearAll();
            _prefab = new GameObject("TestPrefab");
            _prefab.AddComponent<CountingPoolable>();
        }

        [TearDown]
        public void TearDown()
        {
            PoolService.ClearAll();
            Object.DestroyImmediate(_prefab);
        }

        [Test]
        public void Spawn_PlacesActiveObjectAtPosition()
        {
            GameObject go = PoolService.Spawn(_prefab, new Vector3(1, 2, 3), Quaternion.identity);
            Assert.IsTrue(go.activeSelf);
            Assert.AreEqual(new Vector3(1, 2, 3), go.transform.position);
        }

        [Test]
        public void Release_ThenSpawn_ReusesSameInstance()
        {
            GameObject first = PoolService.Spawn(_prefab, Vector3.zero, Quaternion.identity);
            PoolService.Release(first);
            Assert.IsFalse(first.activeSelf);

            GameObject second = PoolService.Spawn(_prefab, Vector3.one, Quaternion.identity);
            Assert.AreSame(first, second);
            Assert.AreEqual(1, PoolService.GetPool(_prefab).CreatedCount);
        }

        [Test]
        public void Poolable_ReceivesCallbacks()
        {
            GameObject go = PoolService.Spawn(_prefab, Vector3.zero, Quaternion.identity);
            var p = go.GetComponent<CountingPoolable>();
            Assert.AreEqual(1, p.Spawned);
            PoolService.Release(go);
            Assert.AreEqual(1, p.Despawned);
        }

        [Test]
        public void DoubleRelease_IsIgnored()
        {
            GameObject go = PoolService.Spawn(_prefab, Vector3.zero, Quaternion.identity);
            PoolService.Release(go);
            PoolService.Release(go);
            Assert.AreEqual(1, PoolService.GetPool(_prefab).CountInactive);
            Assert.AreEqual(1, go.GetComponent<CountingPoolable>().Despawned);
        }

        [Test]
        public void Prewarm_CreatesInactiveObjects_WithoutSpawnCallbacks()
        {
            PoolService.Prewarm(_prefab, 5);
            PrefabPool pool = PoolService.GetPool(_prefab);
            Assert.AreEqual(5, pool.CountInactive);
            Assert.AreEqual(5, pool.CreatedCount);

            // Spawn 5 lần sau khi prewarm không phải tạo thêm object nào.
            for (int i = 0; i < 5; i++) PoolService.Spawn(_prefab, Vector3.zero, Quaternion.identity);
            Assert.AreEqual(5, pool.CreatedCount);
        }
    }
}
