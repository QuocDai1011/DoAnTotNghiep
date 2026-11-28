using System.Collections.Generic;
using System.IO;
using System.Linq;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Abilities.Swordsman;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Rewards;
using MushroomHollow.Gameplay.Stats;
using MushroomHollow.UI.Rewards;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Editor.Items
{
    /// <summary>
    /// Dựng nội dung T8 bằng code: 12 vật phẩm (8 của GDD + 4 đã chốt), 6 phước lành 2 cấp, GameDatabase,
    /// prefab quả cầu thưởng / Hạt Vàng / quả máu, bảng chọn thưởng trên PF_Core_Services,
    /// component túi đồ/ví/phước lành trên PF_Player_Base, RewardDirector trong scene Dungeon và Sandbox_Room.
    /// </summary>
    public static class ItemContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string ItemDir = Root + "Data/Items/";
        private const string BoonDir = Root + "Data/Boons/";
        private const string FxDir = Root + "Prefabs/FX/";
        private const string PickupDir = Root + "Prefabs/Pickups/";
        private const string MatDir = Root + "Art/Materials/";
        private const string DbPath = Root + "Resources/GameDatabase.asset";
        private const string ServicesPath = Root + "Resources/PF_Core_Services.prefab";
        private const string PlayerPrefab = Root + "Prefabs/Player/PF_Player_Base.prefab";

        [MenuItem("Mushroom Hollow/Items/Build Items + Boons + Rewards")]
        public static void BuildMenu() => Debug.Log("[ItemContentBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            foreach (string d in new[] { ItemDir, BoonDir, PickupDir }) Directory.CreateDirectory(d);
            var log = new System.Text.StringBuilder();

            ItemDefinition[] items = BuildItems();
            BoonDefinition[] boons = BuildBoons();
            log.AppendLine($"{items.Length} vật phẩm, {boons.Length} phước lành");

            BuildDatabase(items, boons);
            RewardOrb orb = BuildOrb();
            Pickup gold = BuildPickup("PF_Pickup_Gold", PickupKind.Gold, new Color(1f, 0.8f, 0.2f), new Color(1.6f, 1.1f, 0.2f), 0.22f);
            Pickup heart = BuildPickup("PF_Pickup_Health", PickupKind.Health, new Color(1f, 0.3f, 0.35f), new Color(1.4f, 0.2f, 0.25f), 0.32f);

            var zone = AssetDatabase.LoadAssetAtPath<EffectZone>(FxDir + "PF_FX_EffectZone.prefab");
            var lunge = AssetDatabase.LoadAssetAtPath<LungeAbility>(Root + "Data/Abilities/ABL_Lunge.asset");
            Set(lunge, "_fireTrailZone", zone);

            UpdatePlayer();
            UpdateServices();
            AssetDatabase.SaveAssets();
            log.AppendLine(AddDirector(Root + "Scenes/Dungeon.unity"));
            log.AppendLine(AddDirector(Root + "Scenes/Sandbox_Room.unity"));
            return log.ToString();
        }

        // ================= Vật phẩm =================

        private static ItemDefinition[] BuildItems()
        {
            var list = new List<ItemDefinition>
            {
                Item("ITM_RedCap", "item.red_cap", "Nấm Đỏ Cứng Cáp", "+15 máu tối đa.", ItemRarity.Common, 99,
                    Stat(StatType.MaxHealthFlat, 15f)),
                Item("ITM_WindFeather", "item.wind_feather", "Lông Vũ Gió", "+8% tốc độ chạy.", ItemRarity.Common, 99,
                    Stat(StatType.MoveSpeedPercent, 0.08f)),
                Item("ITM_Whetstone", "item.whetstone", "Đá Mài Nhỏ", "+10% sát thương đòn thường.", ItemRarity.Common, 99,
                    Stat(StatType.PrimaryDamagePercent, 0.10f)),
                Item("ITM_FireflyLens", "item.firefly_lens", "Kính Lúp Đom Đóm", "+5% tỉ lệ chí mạng.", ItemRarity.Common, 99,
                    Stat(StatType.CritChance, 0.05f)),
                Item("ITM_GoldPouch", "item.gold_pouch", "Túi Hạt Vàng", "+20% Hạt Vàng nhặt được.", ItemRarity.Common, 99,
                    Stat(StatType.GoldGainPercent, 0.20f)),

                Item("ITM_MagicDew", "item.magic_dew", "Giọt Sương Ma Thuật", "Hồi 2 máu mỗi khi hạ quái (+2 mỗi lần nhặt thêm).", ItemRarity.Rare, 99,
                    new OnKillHealEffect { Heal = 2f, PerExtraStack = 2f }),
                Item("ITM_StormEye", "item.storm_eye", "Mắt Bão", "15% cơ hội đòn đánh phóng sét sang 2 quái gần (+10% mỗi lần nhặt thêm).", ItemRarity.Rare, 99,
                    new OnHitProcEffect { ChanceStat = StatType.ChainLightningChance, Chance = 0.15f, PerExtraStack = 0.10f }),
                Item("ITM_ThornShell", "item.thorn_shell", "Vỏ Ốc Gai", "Phản 20% sát thương cận chiến nhận vào (+20% mỗi lần nhặt thêm).", ItemRarity.Rare, 99,
                    Stat(StatType.ReflectMeleePercent, 0.20f)),
                Item("ITM_FireSpore", "item.fire_spore", "Bào Tử Lửa", "Đòn thường có 15% cơ hội đốt cháy 2 s (+10% mỗi lần nhặt thêm).", ItemRarity.Rare, 99,
                    new OnHitProcEffect { ChanceStat = StatType.IgniteOnHitChance, Chance = 0.15f, PerExtraStack = 0.10f }),
                Item("ITM_BarkArmor", "item.bark_armor", "Giáp Vỏ Cây", "+8% giáp (tối đa 75%).", ItemRarity.Rare, 99,
                    Stat(StatType.ArmorFlat, 0.08f)),

                Item("ITM_SecondHeart", "item.second_heart", "Trái Tim Thứ Hai", "Hết máu thì hồi sinh 1 lần với 50% máu.", ItemRarity.Legendary, 1,
                    new ExtraLifeEffect { ReviveHealthFraction = 0.5f }),
                Item("ITM_HaloRing", "item.halo_ring", "Nhẫn Hào Quang", "Giảm 30% hồi chiêu mọi kỹ năng.", ItemRarity.Legendary, 1,
                    Stat(StatType.CooldownReduction, 0.30f, 0f)),
            };
            return list.ToArray();
        }

        private static StatModifierEffect Stat(StatType t, float amount, float? perExtra = null) =>
            new() { Stat = t, Amount = amount, PerExtraStack = perExtra ?? amount };

        private static ItemDefinition Item(string file, string id, string name, string desc, ItemRarity rarity, int maxStacks, params ItemEffect[] effects)
        {
            string path = ItemDir + file + ".asset";
            var it = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (it == null)
            {
                it = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(it, path);
            }
            it.EditorSetup(id, name, desc, rarity, maxStacks, effects);
            EditorUtility.SetDirty(it);
            return it;
        }

        // ================= Phước lành =================

        private static BoonDefinition[] BuildBoons()
        {
            ClassDefinition sw = Cls("CLS_Swordsman"), ar = Cls("CLS_Archer"), mg = Cls("CLS_Mage");
            return new[]
            {
                Boon("BON_FireTrail", "boon.fire_trail", "Vệt Lửa", "Lao Tới để lại vệt lửa: quái chạm vào bị đốt cháy 2 s.",
                    "Vệt lửa đốt cháy 4 s.", sw, Abl("ABL_Lunge"),
                    V(AbilityValue.FireTrailBurn, BoonValueMode.Add, 2f, 4f)),
                Boon("BON_WideSlam", "boon.wide_slam", "Chấn Động Lan", "Đại Chấn rộng hơn 50%.",
                    "Đại Chấn rộng gấp đôi và làm choáng 0,5 s.", sw, Abl("ABL_GroundSlam"),
                    V(AbilityValue.Radius, BoonValueMode.Multiply, 1.5f, 2f), V(AbilityValue.StunOnHit, BoonValueMode.Add, 0f, 0.5f)),
                Boon("BON_SplitArrow", "boon.split_arrow", "Tên Tách", "Tên Xuyên trúng tường thì tách thành 3 mũi bật ngược lại.",
                    "Tách thành 5 mũi.", ar, Abl("ABL_PiercingShot"),
                    V(AbilityValue.SplitArrowsOnWall, BoonValueMode.Add, 3f, 5f)),
                Boon("BON_ThornTrap", "boon.thorn_trap", "Bẫy Gai", "Bẫy dây leo gây 100% sát thương khi trói chân.",
                    "Gây 200% sát thương, bẫy rộng hơn 40%.", ar, Abl("ABL_BackJump"),
                    V(AbilityValue.TrapDamageMultiplier, BoonValueMode.Add, 1f, 2f), V(AbilityValue.Radius, BoonValueMode.Multiply, 1f, 1.4f)),
                Boon("BON_BouncingFireball", "boon.bouncing_fireball", "Cầu Nảy", "Cầu Lửa Nấm nảy thêm 1 lần sau khi nổ.",
                    "Nảy thêm 2 lần.", mg, Abl("ABL_Fireball"),
                    V(AbilityValue.Bounces, BoonValueMode.Add, 1f, 2f)),
                Boon("BON_BlinkBlast", "boon.blink_blast", "Dịch Chuyển Nổ", "Dịch Chuyển gây nổ 100% sát thương tại điểm đến.",
                    "Nổ 150% sát thương và đốt cháy 3 s.", mg, Abl("ABL_Blink"),
                    V(AbilityValue.BlastDamageMultiplier, BoonValueMode.Add, 1f, 1.5f), V(AbilityValue.BlastBurn, BoonValueMode.Add, 0f, 3f)),
            };
        }

        private static BoonValue V(AbilityValue k, BoonValueMode m, float l1, float l2) => new() { Key = k, Mode = m, Level1 = l1, Level2 = l2 };
        private static ClassDefinition Cls(string n) => AssetDatabase.LoadAssetAtPath<ClassDefinition>(Root + "Data/Classes/" + n + ".asset");
        private static AbilityDefinition Abl(string n) => AssetDatabase.LoadAssetAtPath<AbilityDefinition>(Root + "Data/Abilities/" + n + ".asset");

        private static BoonDefinition Boon(string file, string id, string name, string d1, string d2, ClassDefinition cls, AbilityDefinition ability, params BoonValue[] values)
        {
            string path = BoonDir + file + ".asset";
            var b = AssetDatabase.LoadAssetAtPath<BoonDefinition>(path);
            if (b == null)
            {
                b = ScriptableObject.CreateInstance<BoonDefinition>();
                AssetDatabase.CreateAsset(b, path);
            }
            b.EditorSetup(id, name, d1, "Cấp 2: " + d2, cls, ability, values);
            EditorUtility.SetDirty(b);
            return b;
        }

        // ================= Database =================

        private static void BuildDatabase(ItemDefinition[] items, BoonDefinition[] boons)
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<GameDatabase>();
                AssetDatabase.CreateAsset(db, DbPath);
            }
            db.EditorSetup(items, boons,
                LoadAll<ClassDefinition>(Root + "Data/Classes"),
                LoadAll<EnemyDefinition>(Root + "Data/Enemies"),
                LoadAll<AbilityDefinition>(Root + "Data/Abilities"));
            EditorUtility.SetDirty(db);
        }

        private static T[] LoadAll<T>(string folder) where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a => a != null).ToArray();

        // ================= Prefab =================

        private static RewardOrb BuildOrb()
        {
            var root = new GameObject("PF_RewardOrb");
            var orb = root.AddComponent<RewardOrb>();
            var spin = new GameObject("Spin").transform;
            spin.SetParent(root.transform, false);
            spin.localPosition = Vector3.up;
            var crystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(crystal.GetComponent<Collider>());
            crystal.name = "Orb";
            crystal.transform.SetParent(spin, false);
            crystal.transform.localScale = Vector3.one * 0.7f;
            var r = crystal.GetComponent<MeshRenderer>();
            r.sharedMaterial = Lit("M_RewardOrb", Color.white, Color.white);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(spin, false);
            light.type = LightType.Point;
            light.range = 4f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
            var disc = new GameObject("Base");
            disc.transform.SetParent(root.transform, false);
            disc.transform.localPosition = Vector3.up * 0.03f;
            disc.AddComponent<MeshFilter>().sharedMesh = Gameplay.Feedback.GroundDisc.SharedMesh;
            disc.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_FX_PoisonPuddle.mat");
            var gd = disc.AddComponent<Gameplay.Feedback.GroundDisc>();
            Set(gd, "_color", new Color(1f, 0.9f, 0.5f, 0.3f));
            disc.transform.localScale = new Vector3(1.6f, 1f, 1.6f);
            Set(orb, "_renderer", r);
            Set(orb, "_light", light);
            Set(orb, "_spin", spin);
            return Save(root, PickupDir + root.name + ".prefab").GetComponent<RewardOrb>();
        }

        private static Pickup BuildPickup(string name, PickupKind kind, Color color, Color emission, float size)
        {
            var root = new GameObject(name);
            var p = root.AddComponent<Pickup>();
            var vis = GameObject.CreatePrimitive(kind == PickupKind.Gold ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
            Object.DestroyImmediate(vis.GetComponent<Collider>());
            vis.name = "Visual";
            vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = Vector3.up * 0.35f;
            vis.transform.localScale = kind == PickupKind.Gold ? new Vector3(size, size * 0.15f, size) : Vector3.one * size;
            if (kind == PickupKind.Gold) vis.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            vis.GetComponent<MeshRenderer>().sharedMaterial = Lit("M_" + name.Replace("PF_", ""), color, emission);
            vis.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetEnum(p, "_kind", (int)kind);
            Set(p, "_visual", vis.transform);
            return Save(root, PickupDir + name + ".prefab").GetComponent<Pickup>();
        }

        // ================= Player / dịch vụ / scene =================

        private static void UpdatePlayer()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                Ensure<PlayerStats>(root);
                Ensure<Inventory>(root);
                Ensure<Wallet>(root);
                Ensure<BoonCollection>(root);
                var proc = Ensure<ItemProcHandler>(root);
                Transform t = root.transform.Find("LightningLine");
                if (t == null)
                {
                    t = new GameObject("LightningLine").transform;
                    t.SetParent(root.transform, false);
                }
                var lr = t.GetComponent<LineRenderer>();
                if (lr == null) lr = t.gameObject.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.widthMultiplier = 0.12f;
                lr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_SlashTrail.mat");
                lr.startColor = lr.endColor = new Color(0.6f, 0.85f, 1f, 0.95f);
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.enabled = false;
                Set(proc, "_lightning", lr);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpdateServices()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ServicesPath);
            try
            {
                var panel = Ensure<RewardChoicePanel>(root);
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                Set(panel, "_font", font);
                PrefabUtility.SaveAsPrefabAsset(root, ServicesPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static string AddDirector(string scenePath)
        {
            string active = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            // Nạp prefab SAU khi mở scene: OpenScene(Single) giải phóng asset không dùng, tham chiếu nạp trước đó sẽ thành rỗng.
            var orb = AssetDatabase.LoadAssetAtPath<RewardOrb>(PickupDir + "PF_RewardOrb.prefab");
            var gold = AssetDatabase.LoadAssetAtPath<Pickup>(PickupDir + "PF_Pickup_Gold.prefab");
            var heart = AssetDatabase.LoadAssetAtPath<Pickup>(PickupDir + "PF_Pickup_Health.prefab");
            GameObject host = null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.GetComponent<FloorManager>() != null) host = go;
            if (host == null)
            {
                foreach (GameObject go in scene.GetRootGameObjects()) if (go.name == "RewardDirector") host = go;
                if (host == null) host = new GameObject("RewardDirector");
            }
            var d = Ensure<RewardDirector>(host);
            Set(d, "_orbPrefab", orb);
            Set(d, "_goldPrefab", gold);
            Set(d, "_healthPrefab", heart);
            var fm = host.GetComponent<FloorManager>();
            if (fm != null) Set(d, "_floor", fm);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!string.IsNullOrEmpty(active) && active != scenePath) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
            return "RewardDirector → " + scenePath;
        }

        // ================= Tiện ích =================

        private static Material Lit(string name, Color color, Color emission)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string field, Color value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).enumValueFlag = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
