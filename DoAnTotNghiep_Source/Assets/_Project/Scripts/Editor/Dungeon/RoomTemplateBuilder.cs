using System.Collections.Generic;
using System.IO;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Editor.Dungeon
{
    /// <summary>
    /// Dựng phòng mẫu tạm cho Tầng 1 (T6) bằng code: khối thô có collider + trang trí KayKit Forest.
    /// Mỗi phòng: sàn, 4 tường có khe cửa 3 m ở giữa, mỗi khe có tường chắn (cửa thừa) và cổng (khóa khi đánh),
    /// biểu tượng phòng kế tiếp, điểm xuất hiện quái, WaveSpawner, NavMeshSurface nướng sẵn.
    /// Đồng thời điền FLR_Floor1 (danh sách mẫu, quái, ngân sách) và dựng scene Dungeon.
    /// Chạy lại sẽ ghi đè prefab và asset phòng mẫu.
    /// </summary>
    public static class RoomTemplateBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string PrefabDir = Root + "Prefabs/Rooms/Floor1/";
        private const string NavDir = Root + "Prefabs/Rooms/Floor1/NavMesh/";
        private const string DataDir = Root + "Data/Rooms/Floor1/";
        private const string MatDir = Root + "Art/Materials/";
        private const string FloorConfigPath = Root + "Data/Floors/FLR_Floor1.asset";
        private const string ForestDir = "Assets/ThirdParty/KayKit/KayKit_Forest_Nature_Pack_1.0_FREE/Assets/fbx(unity)/";
        private const string DungeonDir = "Assets/ThirdParty/KayKit/KayKit_Dungeon_Pack_1.1_FREE/Assets/fbx(unity)/";
        public const string DungeonScene = Root + "Scenes/Dungeon.unity";
        private const string SourceScene = Root + "Scenes/Sandbox_Combat.unity";

        internal const float WallHeight = 2.2f;
        internal const float DoorWidth = 3f;

        /// <summary>Chủ đề của một tầng: vật liệu khối thô, trang trí ngoài tường, thư mục lưu (T12: dùng chung cho Tầng 2).</summary>
        internal sealed class Theme
        {
            public string Prefix = "F1";
            public string PrefabDir = RoomTemplateBuilder.PrefabDir;
            public string NavDir = RoomTemplateBuilder.NavDir;
            public string DataDir = RoomTemplateBuilder.DataDir;
            public Material Ground, Wall;
            public System.Action<Transform, float, int> Border;
        }

        internal sealed class Spec
        {
            public string Name;
            public RoomType Type;
            public float Size;
            public int WavesMin, WavesMax;
            public float Budget = 1f;
            public System.Action<Transform, float> Props;
        }

        internal static Material s_ground, s_wall, s_gate, s_icon, s_obstacle, s_portal, s_water;

        [MenuItem("Mushroom Hollow/Dungeon/Build Floor 1 Room Templates + Dungeon Scene")]
        public static void BuildMenu()
        {
            // Lệnh này dựng lại phòng Tầng 1 + scene Dungeon từ đầu, xóa những gì các builder sau đã gắn
            // (trận boss T9, cửa hàng/suối/RunManager T10, Tầng 2–3). Phải chạy lại cả chuỗi builder sau nó.
            if (!EditorUtility.DisplayDialog("Dựng lại Tầng 1 + scene Dungeon?",
                    "Sẽ GHI ĐÈ phòng mẫu Tầng 1 và scene Dungeon, làm mất trận boss, cửa hàng, suối, RunManager, Tầng 2–3 trong scene.\n" +
                    "Sau đó phải chạy lại: Enemies → Build Beetle + Slime King Boss, Items, Run, Floor 2, Floor 3.",
                    "Vẫn dựng lại", "Hủy")) return;
            Debug.Log("[RoomTemplateBuilder]\n" + Build());
        }

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            foreach (string d in new[] { PrefabDir, NavDir, DataDir }) Directory.CreateDirectory(d);
            LoadMaterials();

            var specs = new List<Spec>
            {
                new() { Name = "Start", Type = RoomType.Start, Size = 12f, Props = StartProps },
                new() { Name = "Combat_Small_A", Type = RoomType.Combat, Size = 12f, WavesMin = 1, WavesMax = 2, Props = SmallA },
                new() { Name = "Combat_Small_B", Type = RoomType.Combat, Size = 12f, WavesMin = 1, WavesMax = 2, Props = SmallB },
                new() { Name = "Combat_Large_A", Type = RoomType.Combat, Size = 20f, WavesMin = 2, WavesMax = 3, Props = LargeA },
                new() { Name = "Combat_Large_B", Type = RoomType.Combat, Size = 20f, WavesMin = 2, WavesMax = 3, Props = LargeB },
                new() { Name = "Elite", Type = RoomType.Elite, Size = 20f, WavesMin = 2, WavesMax = 2, Budget = 1.5f, Props = (r, s) => Corners(r, s, 4f) },
                new() { Name = "Boss", Type = RoomType.Boss, Size = 24f, WavesMin = 3, WavesMax = 3, Budget = 2f, Props = (r, s) => Corners(r, s, 5f) },
                new() { Name = "Chest", Type = RoomType.Chest, Size = 12f, Props = ChestProps },
                new() { Name = "Shop", Type = RoomType.Shop, Size = 12f, Props = ShopProps },
                new() { Name = "Spring", Type = RoomType.Spring, Size = 12f, Props = SpringProps },
                new() { Name = "Event", Type = RoomType.Event, Size = 12f, Props = EventProps },
            };

            var theme = new Theme { Ground = s_ground, Wall = s_wall, Border = ForestBorder };
            List<RoomTemplate> templates = BuildTemplates(theme, specs);

            FillFloorConfig(templates);
            AssetDatabase.SaveAssets();
            string scene = BuildDungeonScene();
            return $"{templates.Count} phòng mẫu → {PrefabDir}\n{scene}";
        }

        // ================= Phòng mẫu =================

        /// <summary>Dựng mọi phòng mẫu của một tầng trong scene tạm (để nướng NavMesh mà không đụng scene đang mở).</summary>
        internal static List<RoomTemplate> BuildTemplates(Theme theme, List<Spec> specs)
        {
            LoadMaterials();
            foreach (string d in new[] { theme.PrefabDir, theme.NavDir, theme.DataDir }) Directory.CreateDirectory(d);
            Scene active = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(temp);
            var templates = new List<RoomTemplate>();
            try
            {
                foreach (Spec s in specs) templates.Add(BuildTemplate(s, theme));
            }
            finally
            {
                SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(temp, true);
            }
            return templates;
        }

        private static RoomTemplate BuildTemplate(Spec spec, Theme theme)
        {
            float s = spec.Size, h = s * 0.5f;
            var root = new GameObject($"PF_Room_{theme.Prefix}_{spec.Name}");
            var room = root.AddComponent<RoomInstance>();
            var geo = new GameObject("Geometry").transform;
            geo.SetParent(root.transform, false);

            Block(geo, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(s, 1f, s), theme.Ground);

            // Tường 4 phía, mỗi phía chừa khe cửa ở giữa; góc được phủ bằng đoạn dài thêm 1 m mỗi đầu.
            var sockets = new List<DoorSocket>();
            foreach (DoorMask dir in new[] { DoorMask.North, DoorMask.East, DoorMask.South, DoorMask.West })
            {
                Vector3 outward = DirVec(dir);
                Vector3 along = Vector3.Cross(Vector3.up, outward);
                float seg = (s + 2f - DoorWidth) * 0.5f;
                float off = DoorWidth * 0.5f + seg * 0.5f;
                Vector3 wallCenter = outward * (h + 0.5f) + Vector3.up * WallHeight * 0.5f;
                Vector3 segSize = Abs(along * seg + outward * 1f) + Vector3.up * WallHeight;
                Block(geo, $"Wall_{dir}_A", wallCenter + along * off, segSize, theme.Wall);
                Block(geo, $"Wall_{dir}_B", wallCenter - along * off, segSize, theme.Wall);

                var socketGo = new GameObject("Door_" + dir);
                socketGo.transform.SetParent(root.transform, false);
                socketGo.transform.localPosition = outward * (h + 1f);
                Vector3 gapSize = Abs(along * DoorWidth + outward * 1f) + Vector3.up * WallHeight;
                GameObject plug = Block(socketGo.transform, "WallPlug", -outward * 0.5f + Vector3.up * WallHeight * 0.5f, gapSize, theme.Wall);
                GameObject gate = Block(socketGo.transform, "Gate", -outward * 0.5f + Vector3.up * WallHeight * 0.5f,
                    Abs(along * DoorWidth + outward * 0.6f) + Vector3.up * WallHeight, s_gate);
                var obstacle = gate.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = Vector3.one;
                obstacle.carving = true;
                gate.SetActive(false);

                var icon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(icon.GetComponent<Collider>());
                icon.name = "Icon";
                icon.transform.SetParent(socketGo.transform, false);
                icon.transform.localPosition = -outward * 1.6f + Vector3.up * 3.1f;
                icon.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                icon.GetComponent<MeshRenderer>().sharedMaterial = s_icon;
                icon.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var roomIcon = icon.AddComponent<RoomIcon>();
                icon.SetActive(false);

                var socket = socketGo.AddComponent<DoorSocket>();
                Set(socket, "_direction", (int)dir);
                Set(socket, "_wallPlug", plug);
                Set(socket, "_gate", gate);
                Set(socket, "_icon", roomIcon);
                sockets.Add(socket);
            }

            // Trang trí bên ngoài tường (không có collider, không ảnh hưởng đường đi).
            theme.Border?.Invoke(root.transform, s, StableHash(theme.Prefix + spec.Name));

            // Vật cản + đồ vật riêng của từng mẫu.
            var props = new GameObject("Props").transform;
            props.SetParent(root.transform, false);
            spec.Props?.Invoke(props, s);

            // Điểm xuất hiện quái: hai vòng quanh tâm.
            var points = new List<Transform>();
            if (spec.WavesMax > 0)
            {
                var spRoot = new GameObject("SpawnPoints").transform;
                spRoot.SetParent(root.transform, false);
                int n = s >= 20f ? 10 : 6;
                for (int i = 0; i < n; i++)
                {
                    float radius = (i % 2 == 0 ? 0.33f : 0.22f) * s;
                    float a = (i * 360f / n + 15f) * Mathf.Deg2Rad;
                    var p = new GameObject("SpawnPoint_" + i).transform;
                    p.SetParent(spRoot, false);
                    p.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                    points.Add(p);
                }
                var spawner = new GameObject("WaveSpawner").AddComponent<WaveSpawner>();
                spawner.transform.SetParent(root.transform, false);
                Set(room, "_spawner", spawner);
            }

            if (spec.Type == RoomType.Boss) Set(room, "_revealOnClear", BuildPortal(root.transform));

            Set(room, "_size", s);
            SetArray(room, "_sockets", sockets.ToArray());
            SetArray(room, "_spawnPoints", points.ToArray());

            // NavMesh nướng sẵn trong prefab (cửa thừa đang đóng → NavMesh không lọt ra ngoài phòng).
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();
            string navPath = theme.NavDir + "NM_" + spec.Name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(navPath) != null) AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            string prefabPath = theme.PrefabDir + root.name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);

            string dataPath = $"{theme.DataDir}RMT_{theme.Prefix}_{spec.Name}.asset";
            var t = AssetDatabase.LoadAssetAtPath<RoomTemplate>(dataPath);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<RoomTemplate>();
                AssetDatabase.CreateAsset(t, dataPath);
            }
            Set(t, "_id", $"room.{theme.Prefix.ToLowerInvariant()}.{spec.Name.ToLowerInvariant()}");
            Set(t, "_type", (int)spec.Type);
            Set(t, "_prefab", prefab);
            Set(t, "_size", spec.Size);
            Set(t, "_wavesMin", spec.WavesMin);
            Set(t, "_wavesMax", spec.WavesMax);
            Set(t, "_budgetMultiplier", spec.Budget);
            EditorUtility.SetDirty(t);
            return t;
        }

        internal static GameObject BuildPortal(Transform parent)
        {
            var portal = new GameObject("ExitPortal");
            portal.transform.SetParent(parent, false);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.name = "Ring";
            ring.transform.SetParent(portal.transform, false);
            ring.transform.localScale = new Vector3(2.4f, 0.05f, 2.4f);
            ring.transform.localPosition = Vector3.up * 0.05f;
            ring.GetComponent<MeshRenderer>().sharedMaterial = s_portal;
            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(core.GetComponent<Collider>());
            core.name = "Crystal";
            core.transform.SetParent(portal.transform, false);
            core.transform.localPosition = Vector3.up * 1.4f;
            core.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            core.transform.localScale = Vector3.one * 0.8f;
            core.GetComponent<MeshRenderer>().sharedMaterial = s_portal;
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(portal.transform, false);
            light.transform.localPosition = Vector3.up * 1.5f;
            light.type = LightType.Point;
            light.color = new Color(0.7f, 0.4f, 1f);
            light.range = 6f;
            light.intensity = 3f;
            var p = portal.AddComponent<ExitPortal>();
            Set(p, "_visual", core.transform);
            portal.SetActive(false);
            return portal;
        }

        // ---------- Đồ vật theo mẫu ----------
        private static void StartProps(Transform r, float s)
        {
            // "Tượng Cây Mẹ" tạm: cây lớn trên bệ đá ở góc bắc.
            Block(r, "Statue_Base", new Vector3(0f, 0.3f, s * 0.28f), new Vector3(2f, 0.6f, 2f), s_obstacle);
            Model(r, ForestDir + "Tree_4_A_Color1.fbx", new Vector3(0f, 0.6f, s * 0.28f), 0f, 1f);
        }

        private static void SmallA(Transform r, float s)
        {
            Block(r, "Rock_A", new Vector3(-2.5f, 0.6f, 1.5f), new Vector3(1.4f, 1.2f, 1.4f), s_obstacle);
            Block(r, "Rock_B", new Vector3(2.5f, 0.6f, -1.5f), new Vector3(1.4f, 1.2f, 1.4f), s_obstacle);
            Model(r, ForestDir + "Rock_3_A_Color1.fbx", new Vector3(-2.5f, 1.2f, 1.5f), 30f, 1.2f);
        }

        private static void SmallB(Transform r, float s)
        {
            Block(r, "Stump", new Vector3(0f, 0.75f, 0f), new Vector3(1.6f, 1.5f, 1.6f), s_obstacle);
            Model(r, ForestDir + "Tree_Bare_1_A_Color1.fbx", new Vector3(0f, 1.5f, 0f), 0f, 1f);
        }

        private static void LargeA(Transform r, float s)
        {
            foreach (Vector3 p in new[] { new Vector3(-4f, 0f, 4f), new Vector3(4f, 0f, 4f), new Vector3(-4f, 0f, -4f), new Vector3(4f, 0f, -4f) })
                Block(r, "Pillar", p + Vector3.up * 1f, new Vector3(1.4f, 2f, 1.4f), s_obstacle);
        }

        private static void LargeB(Transform r, float s)
        {
            Block(r, "LowWall_A", new Vector3(-3f, 0.5f, 3f), new Vector3(6f, 1f, 1f), s_obstacle);
            Block(r, "LowWall_B", new Vector3(3f, 0.5f, -3f), new Vector3(6f, 1f, 1f), s_obstacle);
            Model(r, ForestDir + "Bush_2_A_Color1.fbx", new Vector3(-6f, 1f, 3f), 0f, 2.5f);
        }

        private static void Corners(Transform r, float s, float inset)
        {
            float c = s * 0.5f - inset;
            foreach (Vector3 p in new[] { new Vector3(-c, 0f, c), new Vector3(c, 0f, c), new Vector3(-c, 0f, -c), new Vector3(c, 0f, -c) })
                Block(r, "CornerRock", p + Vector3.up * 0.75f, new Vector3(1.5f, 1.5f, 1.5f), s_obstacle);
        }

        private static void ChestProps(Transform r, float s) => Model(r, DungeonDir + "chest.fbx", Vector3.zero, 180f, 1f, collider: new Vector3(1.7f, 1.3f, 1.45f));

        private static void ShopProps(Transform r, float s)
        {
            Model(r, DungeonDir + "table_medium.fbx", new Vector3(0f, 0f, 2f), 0f, 1f, collider: new Vector3(2f, 1f, 2f));
            Model(r, DungeonDir + "barrel_small.fbx", new Vector3(-2.2f, 0f, 2.4f), 0f, 1f, collider: Vector3.one);
            Model(r, DungeonDir + "barrel_small.fbx", new Vector3(2.2f, 0f, 2.4f), 40f, 1f, collider: Vector3.one);
        }

        private static void SpringProps(Transform r, float s)
        {
            var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(pool.GetComponent<Collider>());
            pool.name = "Spring_Water";
            pool.transform.SetParent(r, false);
            pool.transform.localPosition = Vector3.up * 0.02f;
            pool.transform.localScale = new Vector3(3.5f, 0.02f, 3.5f);
            pool.GetComponent<MeshRenderer>().sharedMaterial = s_water;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Model(r, ForestDir + "Rock_1_A_Color1.fbx", new Vector3(Mathf.Cos(a) * 2f, 0f, Mathf.Sin(a) * 2f), i * 40f, 1.3f);
            }
        }

        private static void EventProps(Transform r, float s)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Model(r, ForestDir + "Rock_3_A_Color1.fbx", new Vector3(Mathf.Cos(a) * 2.5f, 0.3f, Mathf.Sin(a) * 2.5f), i * 60f, 0.9f);
            }
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.name = "Event_Marker";
            marker.transform.SetParent(r, false);
            marker.transform.localPosition = Vector3.up * 1.2f;
            marker.transform.localScale = Vector3.one * 0.7f;
            marker.GetComponent<MeshRenderer>().sharedMaterial = s_portal;
        }

        private static void ForestBorder(Transform root, float s, int seed)
        {
            var decor = new GameObject("ForestDecor").transform;
            decor.SetParent(root, false);
            string[] trees = { "Tree_1_A_Color1", "Tree_2_A_Color1", "Tree_3_A_Color1", "Tree_4_A_Color1" };
            var rng = new System.Random(seed);
            float ring = s * 0.5f + 2.8f;
            int count = Mathf.RoundToInt(s * 1.1f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                Vector3 p = PerimeterPoint(t, ring);
                // Chừa khoảng trống trước 4 khe cửa cho hành lang.
                if (Mathf.Abs(p.x) < DoorWidth + 1.5f || Mathf.Abs(p.z) < DoorWidth + 1.5f) continue;
                p += new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 1.5f;
                Model(decor, ForestDir + trees[rng.Next(trees.Length)] + ".fbx", p, (float)rng.NextDouble() * 360f, 0.8f + (float)rng.NextDouble() * 0.5f);
            }
            // Bụi cỏ trong góc phòng.
            float c = s * 0.5f - 0.8f;
            foreach (Vector3 corner in new[] { new Vector3(-c, 0f, c), new Vector3(c, 0f, c), new Vector3(-c, 0f, -c), new Vector3(c, 0f, -c) })
                Model(decor, ForestDir + "Bush_2_A_Color1.fbx", corner, (float)rng.NextDouble() * 360f, 2.2f);
        }

        internal static Vector3 PerimeterPoint(float t, float half)
        {
            float side = t * 4f;
            int k = Mathf.FloorToInt(side);
            float f = side - k;
            float x = Mathf.Lerp(-half, half, f);
            return k switch
            {
                0 => new Vector3(x, 0f, half),
                1 => new Vector3(half, 0f, -x),
                2 => new Vector3(-x, 0f, -half),
                _ => new Vector3(-half, 0f, x),
            };
        }

        // ================= Floor config + scene =================

        private static void FillFloorConfig(List<RoomTemplate> templates)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath);
            if (cfg == null) throw new System.Exception("Thiếu " + FloorConfigPath);
            var so = new SerializedObject(cfg);
            SerializedProperty t = so.FindProperty("_templates");
            t.arraySize = templates.Count;
            for (int i = 0; i < templates.Count; i++) t.GetArrayElementAtIndex(i).objectReferenceValue = templates[i];
            SerializedProperty e = so.FindProperty("_enemies");
            var enemies = new[]
            {
                AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Root + "Data/Enemies/ENM_SlimeMold.asset"),
                AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Root + "Data/Enemies/ENM_SporeShooter.asset"),
            };
            e.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++) e.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);
        }

        private static string BuildDungeonScene()
        {
            Scene src = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(src, DungeonScene, true);
            Scene scene = EditorSceneManager.OpenScene(DungeonScene, OpenSceneMode.Single);
            PlayerController player = null;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "Environment" || go.name == "Dummies") Object.DestroyImmediate(go);
                else if (go.name == "Player")
                {
                    player = go.GetComponent<PlayerController>();
                    if (go.GetComponent<DebugAutoRevive>() == null) go.AddComponent<DebugAutoRevive>();
                }
            }
            var director = new GameObject("DungeonDirector");
            var rm = director.AddComponent<RoomManager>();
            var fm = director.AddComponent<FloorManager>();
            Set(fm, "_config", AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath));
            Set(fm, "_roomManager", rm);
            Set(fm, "_player", player);
            Set(fm, "_corridorFloor", s_ground);
            Set(fm, "_corridorWall", s_wall);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "Scene " + DungeonScene;
        }

        // ================= Tiện ích =================

        internal static void LoadMaterials()
        {
            s_ground = Lit("M_Forest_Ground", new Color(0.33f, 0.42f, 0.24f));
            s_wall = Lit("M_Forest_Wall", new Color(0.32f, 0.27f, 0.22f));
            s_obstacle = Lit("M_Forest_Obstacle", new Color(0.45f, 0.42f, 0.38f));
            s_icon = Lit("M_RoomIcon", Color.white, emissive: Color.white);
            s_portal = Lit("M_Portal", new Color(0.6f, 0.35f, 0.95f), emissive: new Color(0.9f, 0.5f, 2.2f));
            s_water = Lit("M_Spring_Water", new Color(0.25f, 0.7f, 0.9f), emissive: new Color(0.1f, 0.4f, 0.6f));
            s_gate = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_FX_Telegraph.mat");
        }

        internal static Material Lit(string name, Color color, Color? emissive = null)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.15f);
            if (emissive.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissive.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = PhysicsLayers.Environment;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        internal static void Model(Transform parent, string path, Vector3 pos, float yaw, float scale, Vector3? collider = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { Debug.LogWarning("Không tìm thấy " + path); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (collider.HasValue)
            {
                go.layer = PhysicsLayers.Environment;
                var box = go.AddComponent<BoxCollider>();
                box.size = collider.Value;
                box.center = Vector3.up * collider.Value.y * 0.5f;
            }
        }

        /// <summary>Hash ổn định giữa các lần chạy (string.GetHashCode đổi theo tiến trình) để trang trí không đổi chỗ mỗi lần dựng.</summary>
        internal static int StableHash(string text)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in text) h = h * 31 + c;
                return h;
            }
        }

        private static Vector3 DirVec(DoorMask d) => d switch
        {
            DoorMask.North => Vector3.forward,
            DoorMask.East => Vector3.right,
            DoorMask.South => Vector3.back,
            _ => Vector3.left,
        };

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field) ?? throw new System.Exception($"{target.GetType().Name} không có {field}");
            switch (value)
            {
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueFlag = i; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                case Object o: p.objectReferenceValue = o; break;
                default: throw new System.Exception("Kiểu chưa hỗ trợ");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
