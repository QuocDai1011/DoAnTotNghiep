using UnityEngine;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Tạo các dịch vụ tồn tại suốt game (GameManager; sau này thêm AudioManager, SaveService, NetBootstrap)
    /// TRƯỚC khi scene đầu tiên được nạp. Nhờ vậy bấm Play ở bất kỳ scene nào (Sandbox_*, Village...)
    /// cũng có đủ dịch vụ, không bắt buộc phải bắt đầu từ scene Boot.
    /// Prefab dịch vụ: Assets/_Project/Resources/PF_Core_Services.prefab
    /// </summary>
    public static class CoreBootstrapper
    {
        public const string ServicesPrefabPath = "PF_Core_Services";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateServices()
        {
            if (GameManager.Instance != null) return;

            GameObject prefab = Resources.Load<GameObject>(ServicesPrefabPath);
            GameObject services;
            if (prefab != null)
            {
                services = Object.Instantiate(prefab);
            }
            else
            {
                Debug.LogWarning($"[CoreBootstrapper] Không tìm thấy Resources/{ServicesPrefabPath}, tạo dịch vụ mặc định.");
                services = new GameObject();
                services.AddComponent<GameManager>();
            }
            services.name = "[CoreServices]";
            Object.DontDestroyOnLoad(services);
        }
    }
}
