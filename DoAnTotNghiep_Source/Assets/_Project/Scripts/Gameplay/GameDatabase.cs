using System.Collections.Generic;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Items;
using UnityEngine;

namespace MushroomHollow.Gameplay
{
    /// <summary>
    /// Danh mục mọi dữ liệu thiết kế, tra theo id (TDD mục 8). File lưu và mạng chỉ gửi id (ví dụ "item.second_heart"),
    /// rồi dùng GameDatabase để lấy lại asset. Nằm trong Resources nên nạp được ở mọi scene.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Game Database", fileName = "GameDatabase")]
    public sealed class GameDatabase : ScriptableObject
    {
        public const string ResourcePath = "GameDatabase";

        [SerializeField] private ItemDefinition[] _items;
        [SerializeField] private BoonDefinition[] _boons;
        [SerializeField] private ClassDefinition[] _classes;
        [SerializeField] private EnemyDefinition[] _enemies;
        [SerializeField] private AbilityDefinition[] _abilities;
        [Header("Hiệu ứng dùng chung (nạp được ở mọi scene)")]
        [SerializeField] private GameObject _telegraphCircle;
        [Header("Co-op (T18)")]
        [Tooltip("Prefab đạn của người chơi: máy khác dựng lại hình ảnh theo chỉ số trong danh sách này.")]
        [SerializeField] private GameObject[] _netProjectiles;
        [SerializeField] private Material _ghostMaterial;
        [SerializeField] private Material _teamRingMaterial;
        [SerializeField] private GameObject _pingMarker;

        private Dictionary<string, DefinitionBase> _byId;
        private static GameDatabase s_instance;

        public static GameDatabase Instance => s_instance != null ? s_instance : s_instance = Resources.Load<GameDatabase>(ResourcePath);

        public IReadOnlyList<ItemDefinition> Items => _items;
        public IReadOnlyList<BoonDefinition> Boons => _boons;
        public IReadOnlyList<ClassDefinition> Classes => _classes;
        public IReadOnlyList<EnemyDefinition> Enemies => _enemies;
        public IReadOnlyList<AbilityDefinition> Abilities => _abilities;
        /// <summary>Vòng đỏ báo trước (tinh anh Nổ Tung).</summary>
        public GameObject TelegraphCircle => _telegraphCircle;
        public IReadOnlyList<GameObject> NetProjectiles => _netProjectiles ?? System.Array.Empty<GameObject>();
        /// <summary>Vật liệu trong suốt của hồn ma.</summary>
        public Material GhostMaterial => _ghostMaterial;
        /// <summary>Vòng màu dưới chân đồng đội (màu theo người chơi, đặt bằng MaterialPropertyBlock).</summary>
        public Material TeamRingMaterial => _teamRingMaterial;
        /// <summary>Dấu ping (chuột giữa).</summary>
        public GameObject PingMarker => _pingMarker;

        public T Find<T>(string id) where T : DefinitionBase
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null) Build();
            return _byId.TryGetValue(id, out DefinitionBase d) ? d as T : null;
        }

        private void Build()
        {
            _byId = new Dictionary<string, DefinitionBase>();
            void AddAll<T>(T[] list) where T : DefinitionBase
            {
                if (list == null) return;
                foreach (T d in list)
                    if (d != null && !string.IsNullOrEmpty(d.Id) && !_byId.ContainsKey(d.Id)) _byId.Add(d.Id, d);
            }
            AddAll(_items); AddAll(_boons); AddAll(_classes); AddAll(_enemies); AddAll(_abilities);
        }

        private void OnEnable() => _byId = null;

#if UNITY_EDITOR
        public void EditorSetup(ItemDefinition[] items, BoonDefinition[] boons, ClassDefinition[] classes, EnemyDefinition[] enemies, AbilityDefinition[] abilities)
        {
            _items = items; _boons = boons; _classes = classes; _enemies = enemies; _abilities = abilities;
            _byId = null;
        }

        public void EditorSetupCoop(GameObject[] netProjectiles, Material ghost, Material ring, GameObject ping)
        {
            _netProjectiles = netProjectiles; _ghostMaterial = ghost; _teamRingMaterial = ring; _pingMarker = ping;
        }
#endif
    }
}
