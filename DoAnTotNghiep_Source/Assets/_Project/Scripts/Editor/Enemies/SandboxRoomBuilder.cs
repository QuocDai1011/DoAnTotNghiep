using System.Collections.Generic;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Editor.Enemies
{
    /// <summary>
    /// Tạo scene thử T4 "Sandbox_Room": một phòng chiến đấu nhỏ 16 × 16 m có hành lang phía nam.
    /// Người chơi bước vào phòng thì cửa đóng, quái ra 2 đợt (đợt 1: 3 Slime Mốc; đợt 2: 2 Slime + 2 Nấm Phun,
    /// đúng ngân sách 10 điểm của Tầng 1), dọn sạch thì cửa mở. NavMesh được nướng sẵn bằng NavMeshSurface.
    /// Camera, ánh sáng và Player được sao chép từ Sandbox_Combat.
    /// </summary>
    public static class SandboxRoomBuilder
    {
        private const string SourceScene = "Assets/_Project/Scenes/Sandbox_Combat.unity";
        public const string ScenePath = "Assets/_Project/Scenes/Sandbox_Room.unity";
        private const string MatDir = "Assets/_Project/Art/Materials/";
        private const string DefDir = "Assets/_Project/Data/Enemies/";

        private const float RoomSize = 16f;
        private const float WallHeight = 2.2f;
        private const float DoorWidth = 3f;

        [MenuItem("Mushroom Hollow/Enemies/Build Sandbox Room Scene")]
        public static void BuildMenu() => Debug.Log("[SandboxRoomBuilder] " + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            var source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(source, ScenePath, true);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == "Environment" || go.name == "Dummies") Object.DestroyImmediate(go);

            Material ground = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_Placeholder_Ground.mat");
            Material wall = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_Placeholder_Wall.mat");

            // ---------- Hình học ----------
            var room = new GameObject("Room_Combat_Small");
            float h = RoomSize * 0.5f;
            Block(room.transform, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(RoomSize, 1f, RoomSize), ground);
            Block(room.transform, "Corridor_Floor", new Vector3(0f, -0.5f, -h - 4f), new Vector3(DoorWidth + 1f, 1f, 8f), ground);
            Block(room.transform, "Corridor_Wall_W", new Vector3(-(DoorWidth + 1f) * 0.5f - 0.5f, WallHeight * 0.5f, -h - 4f), new Vector3(1f, WallHeight, 8f), wall);
            Block(room.transform, "Corridor_Wall_E", new Vector3((DoorWidth + 1f) * 0.5f + 0.5f, WallHeight * 0.5f, -h - 4f), new Vector3(1f, WallHeight, 8f), wall);
            Block(room.transform, "Corridor_Wall_S", new Vector3(0f, WallHeight * 0.5f, -h - 8.5f), new Vector3(DoorWidth + 3f, WallHeight, 1f), wall);

            // Tường bắc và nam có khe cửa ở giữa; đông, tây liền.
            WallWithDoor(room.transform, "Wall_N", +h + 0.5f, wall);
            WallWithDoor(room.transform, "Wall_S", -h - 0.5f, wall);
            Block(room.transform, "Wall_E", new Vector3(h + 0.5f, WallHeight * 0.5f, 0f), new Vector3(1f, WallHeight, RoomSize + 2f), wall);
            Block(room.transform, "Wall_W", new Vector3(-h - 0.5f, WallHeight * 0.5f, 0f), new Vector3(1f, WallHeight, RoomSize + 2f), wall);

            // Cột che tầm nhìn (thử Perception + Nấm Phun đi tìm góc bắn).
            Block(room.transform, "Pillar_0", new Vector3(-3.5f, 1f, 2.5f), new Vector3(1.2f, 2f, 1.2f), wall);
            Block(room.transform, "Pillar_1", new Vector3(3.5f, 1f, -2.5f), new Vector3(1.2f, 2f, 1.2f), wall);

            // Cửa: chặn lối khi đang đánh (NavMeshObstacle khoét NavMesh để quái không đi ra).
            GameObject doorS = Door(room.transform, "Door_S", -h - 0.5f, wall);
            GameObject doorN = Door(room.transform, "Door_N", +h + 0.5f, wall);

            // ---------- NavMesh ----------
            var surface = room.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            // Nướng đồng bộ rồi lưu NavMeshData thành asset cạnh scene.
            surface.BuildNavMesh();
            string dataDir = ScenePath.Replace(".unity", "");
            System.IO.Directory.CreateDirectory(dataDir);
            string dataPath = dataDir + "/NavMesh-Room_Combat_Small.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(dataPath) != null) AssetDatabase.DeleteAsset(dataPath);
            AssetDatabase.CreateAsset(surface.navMeshData, dataPath);

            // ---------- Đợt quái ----------
            var spawnerGo = new GameObject("WaveSpawner");
            spawnerGo.transform.SetParent(room.transform, false);
            var points = new List<Transform>();
            Vector3[] spots =
            {
                new(-5.5f, 0f, 5.5f), new(5.5f, 0f, 5.5f), new(0f, 0f, 6f), new(-6f, 0f, -1f),
                new(6f, 0f, 1f), new(-2f, 0f, 3.5f), new(2.5f, 0f, 4f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var p = new GameObject("SpawnPoint_" + i).transform;
                p.SetParent(spawnerGo.transform, false);
                p.localPosition = spots[i];
                points.Add(p);
            }
            var spawner = spawnerGo.AddComponent<WaveSpawner>();
            var slime = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefDir + "ENM_SlimeMold.asset");
            var spore = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefDir + "ENM_SporeShooter.asset");
            var so = new SerializedObject(spawner);
            SerializedProperty waves = so.FindProperty("_waves");
            waves.arraySize = 2;
            FillWave(waves.GetArrayElementAtIndex(0), 0.8f, (slime, 3));
            FillWave(waves.GetArrayElementAtIndex(1), 1.5f, (slime, 2), (spore, 2));
            SerializedProperty sp = so.FindProperty("_spawnPoints");
            sp.arraySize = points.Count;
            for (int i = 0; i < points.Count; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            so.FindProperty("_roomSize").vector3Value = new Vector3(RoomSize, 4f, RoomSize);
            SerializedProperty doors = so.FindProperty("_doors");
            doors.arraySize = 2;
            doors.GetArrayElementAtIndex(0).objectReferenceValue = doorS;
            doors.GetArrayElementAtIndex(1).objectReferenceValue = doorN;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---------- Người chơi ----------
            Vector3 start = new(0f, 0.05f, -h - 5f);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "PlayerSpawn") go.transform.position = start;
                if (go.name == "Player")
                {
                    go.transform.SetPositionAndRotation(start, Quaternion.identity);
                    if (go.GetComponent<DebugAutoRevive>() == null) go.AddComponent<DebugAutoRevive>();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings();
            return "Scene " + ScenePath + ", NavMesh " + dataPath;
        }

        private static void FillWave(SerializedProperty wave, float delay, params (EnemyDefinition def, int count)[] entries)
        {
            wave.FindPropertyRelative("DelayBefore").floatValue = delay;
            SerializedProperty list = wave.FindPropertyRelative("Entries");
            list.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Enemy").objectReferenceValue = entries[i].def;
                e.FindPropertyRelative("Count").intValue = entries[i].count;
            }
        }

        private static void WallWithDoor(Transform parent, string name, float z, Material mat)
        {
            float segment = (RoomSize + 2f - DoorWidth) * 0.5f;
            float offset = DoorWidth * 0.5f + segment * 0.5f;
            Block(parent, name + "_L", new Vector3(-offset, WallHeight * 0.5f, z), new Vector3(segment, WallHeight, 1f), mat);
            Block(parent, name + "_R", new Vector3(offset, WallHeight * 0.5f, z), new Vector3(segment, WallHeight, 1f), mat);
        }

        private static GameObject Door(Transform parent, string name, float z, Material mat)
        {
            GameObject door = Block(parent, name, new Vector3(0f, WallHeight * 0.5f, z), new Vector3(DoorWidth, WallHeight, 0.6f), mat);
            var obstacle = door.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;
            obstacle.carving = true;
            var r = door.GetComponent<MeshRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_FX_Telegraph.mat");
            door.SetActive(false); // WaveSpawner bật khi bắt đầu trận
            return door;
        }

        private static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = PhysicsLayers.Environment;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
