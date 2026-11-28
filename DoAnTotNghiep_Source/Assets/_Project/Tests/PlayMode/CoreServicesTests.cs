using System.Collections;
using MushroomHollow.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    public class CoreServicesTests
    {
        [UnityTest]
        public IEnumerator Bootstrapper_CreatesPersistentGameManager()
        {
            yield return null;
            Assert.IsNotNull(GameManager.Instance, "CoreBootstrapper phải tạo GameManager trước khi nạp scene.");
            Assert.AreEqual("DontDestroyOnLoad", GameManager.Instance.gameObject.scene.name);
        }

        [UnityTest]
        public IEnumerator PoolService_Spawn_DoesNotInstantiateAfterPrewarm()
        {
            var prefab = new GameObject("PlayModePrefab");
            PoolService.Prewarm(prefab, 3);
            PrefabPool pool = PoolService.GetPool(prefab);

            var spawned = new GameObject[3];
            for (int i = 0; i < 3; i++) spawned[i] = PoolService.Spawn(prefab, Vector3.zero, Quaternion.identity);
            for (int i = 0; i < 3; i++) PoolService.Release(spawned[i]);
            yield return null;

            Assert.AreEqual(3, pool.CreatedCount);
            Assert.AreEqual(3, pool.CountInactive);

            PoolService.ClearAll();
            Object.Destroy(prefab);
        }
    }
}
