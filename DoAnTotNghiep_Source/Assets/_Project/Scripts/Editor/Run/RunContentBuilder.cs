using System.Collections.Generic;
using System.IO;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Rewards;
using MushroomHollow.Gameplay.Run;
using MushroomHollow.UI.Hud;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Editor.Run
{
    /// <summary>
    /// Dựng nội dung T10 bằng code: HUD + minimap + màn kết thúc run trên PF_Core_Services, cửa hàng và suối trong phòng mẫu,
    /// RunManager + phím debug trong scene Dungeon (bỏ tự hồi sinh), tên tiếng Việt của kỹ năng.
    /// Kèm menu build bản Windows cho Playtest 1.
    /// </summary>
    public static class RunContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string ServicesPath = Root + "Resources/PF_Core_Services.prefab";
        private const string RoomDir = Root + "Prefabs/Rooms/Floor1/";
        private const string DungeonScene = Root + "Scenes/Dungeon.unity";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string FallbackFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset";
        public const string BuildDir = "Builds/Playtest1";
        public const string BuildVersion = "0.2.0";
        public const string BuildDir2 = "Builds/Playtest2";
        public const string BuildVersion2 = "0.3.0";
        public const string BuildDirAlpha = "Builds/Alpha";
        public const string BuildVersionAlpha = "0.3.1";

        private static readonly Dictionary<string, string> AbilityNames = new()
        {
            { "ABL_MushroomShield", "Khiên Mũ Nấm" }, { "ABL_Lunge", "Lao Tới" }, { "ABL_GroundSlam", "Đại Chấn" },
            { "ABL_PiercingShot", "Tên Xuyên" }, { "ABL_BackJump", "Nhảy Lùi" }, { "ABL_ArrowRain", "Mưa Tên" },
            { "ABL_Fireball", "Cầu Lửa Nấm" }, { "ABL_Blink", "Dịch Chuyển" }, { "ABL_HealingAura", "Vòng Sáng Chữa Lành" },
        };

        [MenuItem("Mushroom Hollow/Run/Build HUD + Shop + Spring + Run Flow")]
        public static void BuildMenu() => Debug.Log("[RunContentBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            var log = new System.Text.StringBuilder();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

            // Tên kỹ năng
            foreach (var kv in AbilityNames)
            {
                var a = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(Root + "Data/Abilities/" + kv.Key + ".asset");
                if (a == null) continue;
                Set(a, "_displayName", kv.Value);
                EditorUtility.SetDirty(a);
            }

            // Font dự phòng động: xóa ký tự sinh tạm khi build để file không phình.
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            if (fallback != null)
            {
                var so = new SerializedObject(fallback);
                SerializedProperty p = so.FindProperty("m_ClearDynamicDataOnBuild");
                if (p != null) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            }

            // UI trên dịch vụ
            GameObject services = PrefabUtility.LoadPrefabContents(ServicesPath);
            try
            {
                Set(Ensure<GameHud>(services), "_font", font);
                Ensure<MinimapView>(services);
                Set(Ensure<RunEndPanel>(services), "_font", font);
                PrefabUtility.SaveAsPrefabAsset(services, ServicesPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(services); }
            log.AppendLine("HUD, minimap, màn kết thúc → PF_Core_Services");

            // Cửa hàng
            PatchRoom("PF_Room_F1_Shop", root =>
            {
                Transform t = FindOrCreate(root.transform, "ShopKeeper", new Vector3(0f, 0f, 1f));
                var shop = Ensure<ShopKeeper>(t.gameObject);
                Set(shop, "_radius", 2.4f);
            });
            // Suối
            var orb = AssetDatabase.LoadAssetAtPath<RewardOrb>(Root + "Prefabs/Pickups/PF_RewardOrb.prefab");
            PatchRoom("PF_Room_F1_Spring", root =>
            {
                Transform t = FindOrCreate(root.transform, "SpringFountain", Vector3.zero);
                var spring = Ensure<SpringFountain>(t.gameObject);
                Set(spring, "_radius", 2.6f);
                Set(spring, "_orbPrefab", orb);
                Transform water = root.transform.Find("Props/Spring_Water");
                if (water != null) Set(spring, "_water", water.GetComponent<Renderer>());
            });
            log.AppendLine("Cửa hàng + suối → phòng mẫu");

            AssetDatabase.SaveAssets();
            log.AppendLine(PatchDungeonScene());
            return log.ToString();
        }

        private static void PatchRoom(string prefabName, System.Action<GameObject> patch)
        {
            string path = RoomDir + prefabName + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                patch(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static string PatchDungeonScene()
        {
            string active = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene(DungeonScene, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "Player")
                {
                    var revive = go.GetComponent<DebugAutoRevive>();
                    if (revive != null) Object.DestroyImmediate(revive, true); // Dungeon: chết là kết thúc run
                }
                if (go.GetComponent<FloorManager>() != null)
                {
                    var rm = Ensure<RunManager>(go);
                    Set(rm, "_floor", go.GetComponent<FloorManager>());
                    Ensure<DebugCheats>(go);
                    Set(go.GetComponent<FloorManager>(), "_debugOverlay", true);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!string.IsNullOrEmpty(active) && active != DungeonScene) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
            return "Dungeon: RunManager + DebugCheats, bỏ DebugAutoRevive";
        }

        // ================= Build playtest =================

        [MenuItem("Mushroom Hollow/Build/Playtest 1 (Windows)")]
        public static void BuildPlaytestMenu() => Debug.Log("[RunContentBuilder] " + BuildPlaytest());

        /// <summary>Build bản Windows 64-bit, chỉ gồm scene Dungeon (mở thẳng vào run). Bản release: không có phím debug.</summary>
        public static string BuildPlaytest() => BuildPlaytest(BuildDir, BuildVersion);

        [MenuItem("Mushroom Hollow/Build/Alpha M3 (Windows)")]
        public static void BuildAlphaMenu() => Debug.Log("[RunContentBuilder] " + BuildPlaytest(BuildDirAlpha, BuildVersionAlpha));

        [MenuItem("Mushroom Hollow/Build/Playtest 2 – 3 tầng (Windows)")]
        public static void BuildPlaytest2Menu() => Debug.Log("[RunContentBuilder] " + BuildPlaytest(BuildDir2, BuildVersion2));

        /// <summary>T13: bản v0.3 chơi trọn 3 tầng (Rừng Nấm → Hang Pha Lê → Lõi Cây Mẹ).</summary>
        public static string BuildPlaytest(string dir, string version)
        {
            PlayerSettings.productName = "Mushroom Hollow";
            PlayerSettings.companyName = "DoAnTotNghiep";
            PlayerSettings.bundleVersion = version;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            Directory.CreateDirectory(dir);
            var options = new BuildPlayerOptions
            {
                // T14: vào game ở làng (Village), xuống hầm qua cổng (Dungeon).
                // T15: MainMenu (chọn khe lưu) → Village → Dungeon; scene nào chưa có thì bỏ qua.
                scenes = System.Array.FindAll(new[] { Root + "Scenes/MainMenu.unity", Root + "Scenes/Village.unity", DungeonScene }, System.IO.File.Exists),
                locationPathName = dir + "/MushroomHollow.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            return $"{s.result} · {s.totalSize / (1024f * 1024f):0.0} MB · {s.totalTime.TotalSeconds:0} s · lỗi {s.totalErrors} · {Path.GetFullPath(options.locationPathName)}";
        }

        // ================= Tiện ích =================

        private static Transform FindOrCreate(Transform parent, string name, Vector3 localPos)
        {
            Transform t = parent.Find(name);
            if (t != null) return t;
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field) ?? throw new System.Exception($"{target.GetType().Name} không có {field}");
            switch (value)
            {
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Object o: p.objectReferenceValue = o; break;
                case null: p.objectReferenceValue = null; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
