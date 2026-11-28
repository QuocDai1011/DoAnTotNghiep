using System.Collections.Generic;
using System.Linq;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Attacks;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.UI.Hud;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using B = MushroomHollow.Editor.Enemies.EnemyContentBuilder;

namespace MushroomHollow.Editor.Enemies
{
    /// <summary>
    /// Dựng nội dung T9 bằng code: Bọ Cánh Cứng (giáp trước, húc), Vua Slime Mốc + 3 slime con, giọt nhớt, sóng chấn,
    /// gắn trận boss vào phòng mẫu Boss, thanh máu boss trên PF_Core_Services, scene thử Sandbox_Boss.
    /// </summary>
    public static class BossContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string ModelDir = Root + "Art/Models/Enemies/";
        private const string PrefabDir = Root + "Prefabs/Enemies/";
        private const string FxDir = Root + "Prefabs/FX/";
        private const string DefDir = Root + "Data/Enemies/";
        private const string BossRoomPrefab = Root + "Prefabs/Rooms/Floor1/PF_Room_F1_Boss.prefab";
        private const string BossRoomTemplate = Root + "Data/Rooms/Floor1/RMT_F1_Boss.asset";
        private const string FloorConfigPath = Root + "Data/Floors/FLR_Floor1.asset";
        private const string ServicesPath = Root + "Resources/PF_Core_Services.prefab";
        private const string DbPath = Root + "Resources/GameDatabase.asset";
        public const string BossScene = Root + "Scenes/Sandbox_Boss.unity";

        [MenuItem("Mushroom Hollow/Enemies/Build Beetle + Slime King Boss")]
        public static void BuildMenu() => Debug.Log("[BossContentBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            var log = new System.Text.StringBuilder();
            GameObject telegraph = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_Telegraph_Circle.prefab");
            GameObject burst = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_SporeBurst.prefab");

            // ---------- Bọ Cánh Cứng ----------
            EnemyDefinition beetleDef = Definition();
            GameObject beetle = BuildBeetle(beetleDef, telegraph, burst);
            B.Set(beetleDef, "_prefab", beetle);
            EditorUtility.SetDirty(beetleDef);
            log.AppendLine("Bọ Cánh Cứng: " + beetle.name);

            // ---------- Boss ----------
            EnemyProjectile glob = BuildGlob();
            BossShockwave wave = BuildShockwave();
            SlimeKingFragment fragment = BuildFragment();
            SlimeKingBoss boss = BuildBoss(telegraph, wave, glob, fragment);
            log.AppendLine("Boss: " + boss.name);

            AddBeetleToFloor(beetleDef);
            PatchBossRoom(boss);
            AddBossBar();
            AssetDatabase.SaveAssets();
            log.AppendLine(BuildBossScene(boss));
            return log.ToString();
        }

        // ================= Bọ Cánh Cứng =================

        private static EnemyDefinition Definition()
        {
            string path = DefDir + "ENM_Beetle.asset";
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (d != null) return d;
            d = ScriptableObject.CreateInstance<EnemyDefinition>();
            B.Set(d, "_id", "enemy.beetle"); B.Set(d, "_nameKey", "enemy.beetle");
            B.Set(d, "_role", (int)EnemyRole.Tank); B.Set(d, "_budgetCost", 5); B.Set(d, "_maxHealth", 90);
            B.Set(d, "_damage", 14f); B.Set(d, "_moveSpeed", 2.2f); B.Set(d, "_detectionRadius", 10f);
            B.Set(d, "_attackRange", 6.5f); B.Set(d, "_attackCooldown", 2.5f); B.Set(d, "_knockbackResistance", 0.7f);
            B.Set(d, "_goldDrop", new Vector2Int(2, 5));
            AssetDatabase.CreateAsset(d, path);
            return d;
        }

        private static GameObject BuildBeetle(EnemyDefinition def, GameObject telegraph, GameObject burst)
        {
            GameObject root = B.EnemyRoot("PF_Enemy_Beetle", def, radius: 0.65f, height: 0.9f, burst);
            Transform visual = B.Visual(root, ModelDir + "SM_Beetle.fbx", 1f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.02f);
            B.Set(ev, "_hopFrequency", 4f);
            B.Set(ev, "_telegraphScale", new Vector3(-0.08f, -0.12f, 0.18f)); // co lại, dồn lực ra trước
            B.Hurtbox(root, new Vector3(0f, 0.45f, 0f), 0.7f);
            root.AddComponent<FrontArmor>();

            var hitGo = new GameObject("ChargeHitbox") { layer = PhysicsLayers.EnemyHitbox };
            hitGo.transform.SetParent(root.transform, false);
            var hitbox = hitGo.AddComponent<Hitbox>();
            B.Set(hitbox, "_localCenter", new Vector3(0f, 0.5f, 0.5f));
            B.Set(hitbox, "_radius", 1.1f);
            B.Set(hitbox, "_arcAngle", 140f);
            B.Set(hitbox, "_targetLayers", (LayerMask)PhysicsLayers.PlayerHurtboxMask);

            var charge = root.AddComponent<BeetleChargeAttack>();
            B.Set(charge, "_hitbox", hitbox);
            B.Set(charge, "_telegraphPrefab", telegraph);
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        private static void AddBeetleToFloor(EnemyDefinition beetle)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(FloorConfigPath);
            var so = new SerializedObject(cfg);
            SerializedProperty e = so.FindProperty("_enemies");
            bool has = false;
            for (int i = 0; i < e.arraySize; i++) if (e.GetArrayElementAtIndex(i).objectReferenceValue == beetle) has = true;
            if (!has)
            {
                e.arraySize++;
                e.GetArrayElementAtIndex(e.arraySize - 1).objectReferenceValue = beetle;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DbPath);
            var dso = new SerializedObject(db);
            SerializedProperty de = dso.FindProperty("_enemies");
            var all = AssetDatabase.FindAssets("t:EnemyDefinition", new[] { DefDir }).Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            de.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) de.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            dso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);
            EditorUtility.SetDirty(db);
        }

        // ================= Boss =================

        private static EnemyProjectile BuildGlob()
        {
            var root = new GameObject("PF_Projectile_SlimeGlob");
            var p = root.AddComponent<EnemyProjectile>();
            B.Set(p, "_radius", 0.35f);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.SetParent(root.transform, false);
            ball.transform.localScale = Vector3.one * 0.55f;
            ball.GetComponent<MeshRenderer>().sharedMaterial = B.LitEmissive("M_FX_SlimeGlob", new Color(0.35f, 0.75f, 0.25f), new Color(0.3f, 0.9f, 0.2f));
            return B.Save(root, FxDir + root.name + ".prefab").GetComponent<EnemyProjectile>();
        }

        private static BossShockwave BuildShockwave()
        {
            var root = new GameObject("PF_FX_BossShockwave");
            var w = root.AddComponent<BossShockwave>();
            var ring = new GameObject("Ring");
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = Vector3.up * 0.06f;
            ring.AddComponent<MeshFilter>();
            var r = ring.AddComponent<MeshRenderer>();
            r.sharedMaterial = B.UnlitTransparent("M_FX_Shockwave", new Color(0.85f, 0.65f, 0.35f, 0.75f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            B.Set(w, "_ring", ring.transform);
            return B.Save(root, FxDir + root.name + ".prefab").GetComponent<BossShockwave>();
        }

        private static SlimeKingFragment BuildFragment()
        {
            var root = new GameObject("PF_Boss_SlimeKingFragment") { layer = PhysicsLayers.Enemy };
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.6f; agent.height = 1.1f; agent.angularSpeed = 720f; agent.acceleration = 20f;
            agent.enabled = false;
            Transform visual = B.Visual(root, ModelDir + "SM_SlimeKing.fbx", 1.25f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.15f);
            B.Set(ev, "_telegraphScale", new Vector3(0.28f, -0.35f, 0.28f));
            B.Hurtbox(root, new Vector3(0f, 0.55f, 0f), 0.7f);
            var f = root.AddComponent<SlimeKingFragment>();
            B.Set(f, "_hurtbox", root.GetComponentInChildren<Hurtbox>());
            return B.Save(root, PrefabDir + root.name + ".prefab").GetComponent<SlimeKingFragment>();
        }

        private static SlimeKingBoss BuildBoss(GameObject telegraph, BossShockwave wave, EnemyProjectile glob, SlimeKingFragment fragment)
        {
            var root = new GameObject("PF_Boss_SlimeKing") { layer = PhysicsLayers.Enemy };
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 1.1f; agent.height = 2.2f; agent.angularSpeed = 360f; agent.acceleration = 14f;
            agent.enabled = false;
            var health = root.AddComponent<Health>();
            B.Set(health, "_team", (int)Team.Enemy);
            B.Set(health, "_maxHealth", 900);
            root.AddComponent<Invulnerability>();
            var kb = root.AddComponent<Knockback>();
            B.Set(kb, "_resistance", 1f);
            root.AddComponent<StatusEffectHandler>();
            var perception = root.AddComponent<Perception>();
            B.Set(perception, "_detectionRadius", 40f);
            B.Set(perception, "_reselectInterval", 8f); // co-op: đổi mục tiêu mỗi 8 s
            Transform visual = B.Visual(root, ModelDir + "SM_SlimeKing.fbx", 2.6f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.25f);
            B.Set(ev, "_hopFrequency", 1.8f);
            B.Set(ev, "_referenceSpeed", 2.6f);
            B.Set(ev, "_telegraphScale", new Vector3(0.25f, -0.3f, 0.25f));
            B.Hurtbox(root, new Vector3(0f, 1.1f, 0f), 1.35f);
            root.AddComponent<HitFlash>();
            var boss = root.AddComponent<SlimeKingBoss>();
            B.Set(boss, "_visualRoot", visual);
            B.Set(boss, "_hurtboxCollider", root.GetComponentInChildren<Hurtbox>().GetComponent<Collider>());
            B.Set(boss, "_telegraphPrefab", telegraph);
            B.Set(boss, "_shockwavePrefab", wave);
            B.Set(boss, "_globPrefab", glob);
            B.Set(boss, "_fragmentPrefab", fragment);
            return B.Save(root, PrefabDir + root.name + ".prefab").GetComponent<SlimeKingBoss>();
        }

        // ================= Phòng boss, HUD, scene =================

        private static void PatchBossRoom(SlimeKingBoss boss)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BossRoomPrefab);
            try
            {
                Transform t = root.transform.Find("BossEncounter");
                if (t == null)
                {
                    t = new GameObject("BossEncounter").transform;
                    t.SetParent(root.transform, false);
                    t.localPosition = new Vector3(0f, 0f, 2f);
                }
                var enc = t.GetComponent<BossEncounter>();
                if (enc == null) enc = t.gameObject.AddComponent<BossEncounter>();
                B.Set(enc, "_bossPrefab", boss.gameObject);
                B.Set(enc, "_spawnPoint", t);
                PrefabUtility.SaveAsPrefabAsset(root, BossRoomPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            var tmpl = AssetDatabase.LoadAssetAtPath<RoomTemplate>(BossRoomTemplate);
            B.Set(tmpl, "_wavesMin", 0);
            B.Set(tmpl, "_wavesMax", 0); // trận boss thay cho đợt quái
            EditorUtility.SetDirty(tmpl);
        }

        private static void AddBossBar()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ServicesPath);
            try
            {
                var bar = root.GetComponent<BossHealthBar>();
                if (bar == null) bar = root.AddComponent<BossHealthBar>();
                B.Set(bar, "_font", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset"));
                PrefabUtility.SaveAsPrefabAsset(root, ServicesPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static string BuildBossScene(SlimeKingBoss boss)
        {
            Scene src = EditorSceneManager.OpenScene(Root + "Scenes/Sandbox_Combat.unity", OpenSceneMode.Single);
            EditorSceneManager.SaveScene(src, BossScene, true);
            Scene scene = EditorSceneManager.OpenScene(BossScene, OpenSceneMode.Single);
            boss = AssetDatabase.LoadAssetAtPath<SlimeKingBoss>(PrefabDir + "PF_Boss_SlimeKing.prefab"); // nạp lại sau OpenScene
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "Environment" || go.name == "Dummies") Object.DestroyImmediate(go);
                else if (go.name == "Player")
                {
                    go.transform.position = new Vector3(0f, 0.05f, -9f);
                    if (go.GetComponent<DebugAutoRevive>() == null) go.AddComponent<DebugAutoRevive>();
                }
            }
            Material ground = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/M_Forest_Ground.mat");
            Material wall = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/M_Forest_Wall.mat");
            var arena = new GameObject("Arena");
            Block(arena.transform, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f), ground);
            Block(arena.transform, "Wall_N", new Vector3(0f, 1.1f, 12.5f), new Vector3(26f, 2.2f, 1f), wall);
            Block(arena.transform, "Wall_S", new Vector3(0f, 1.1f, -12.5f), new Vector3(26f, 2.2f, 1f), wall);
            Block(arena.transform, "Wall_E", new Vector3(12.5f, 1.1f, 0f), new Vector3(1f, 2.2f, 26f), wall);
            Block(arena.transform, "Wall_W", new Vector3(-12.5f, 1.1f, 0f), new Vector3(1f, 2.2f, 26f), wall);
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();
            string navDir = BossScene.Replace(".unity", "");
            System.IO.Directory.CreateDirectory(navDir);
            string navPath = navDir + "/NavMesh-Arena.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(navPath) != null) AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            var encGo = new GameObject("BossEncounter");
            encGo.transform.position = new Vector3(0f, 0f, 2f);
            var enc = encGo.AddComponent<BossEncounter>();
            B.Set(enc, "_bossPrefab", boss.gameObject);
            B.Set(enc, "_spawnPoint", encGo.transform);
            B.Set(enc, "_autoStart", true);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == BossScene)) { scenes.Add(new EditorBuildSettingsScene(BossScene, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
            return "Scene " + BossScene;
        }

        private static void Block(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = PhysicsLayers.Environment;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
