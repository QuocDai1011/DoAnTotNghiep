using System.Collections.Generic;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Enemies;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Bảng loại quái dùng chung cho mọi máy (ảnh chụp phòng gửi chỉ số thay vì tên prefab).
    /// Thứ tự cố định: quái trong GameDatabase, rồi các con sinh ra (slime con, con của Mẹ Đẻ Mốc) theo thứ tự duyệt.
    /// </summary>
    public static class EnemyKinds
    {
        private static List<GameObject> s_prefabs;
        private static Dictionary<string, int> s_byDefinition;

        public static int Count { get { Ensure(); return s_prefabs.Count; } }

        public static GameObject Prefab(int kind)
        {
            Ensure();
            return kind >= 0 && kind < s_prefabs.Count ? s_prefabs[kind] : null;
        }

        /// <summary>Chỉ số loại của một con quái (theo EnemyDefinition), -1 nếu không có trong bảng.</summary>
        public static int Of(EnemyBrain brain)
        {
            Ensure();
            EnemyDefinition def = brain != null ? brain.Definition : null;
            return def != null && s_byDefinition.TryGetValue(def.Id, out int k) ? k : -1;
        }

        private static void Ensure()
        {
            if (s_prefabs != null) return;
            s_prefabs = new List<GameObject>();
            s_byDefinition = new Dictionary<string, int>();
            GameDatabase db = GameDatabase.Instance;
            if (db == null) return;
            foreach (EnemyDefinition def in db.Enemies) if (def != null) Add(def.Prefab);
            // Các con sinh ra giữa trận (có thể không nằm trong GameDatabase).
            for (int i = 0; i < s_prefabs.Count; i++)
            {
                GameObject p = s_prefabs[i];
                if (p.TryGetComponent(out SlimeSplit split) && split.ChildPrefab != null) Add(split.ChildPrefab.gameObject);
                if (p.TryGetComponent(out MotherMoldBrood brood) && brood.ChildPrefab != null) Add(brood.ChildPrefab.gameObject);
            }
        }

        private static void Add(GameObject prefab)
        {
            if (prefab == null || !prefab.TryGetComponent(out EnemyBrain brain) || brain.Definition == null) return;
            if (s_byDefinition.ContainsKey(brain.Definition.Id)) return;
            s_byDefinition[brain.Definition.Id] = s_prefabs.Count;
            s_prefabs.Add(prefab);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { s_prefabs = null; s_byDefinition = null; }
    }
}
