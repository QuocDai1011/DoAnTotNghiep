using System.Collections.Generic;
using System.IO;
using System.Linq;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Attacks;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Hazards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using B = MushroomHollow.Editor.Enemies.EnemyContentBuilder;
using F2 = MushroomHollow.Editor.Floor2.Floor2ContentBuilder;
using R = MushroomHollow.Editor.Dungeon.RoomTemplateBuilder;

namespace MushroomHollow.Editor.Floor3
{
    /// <summary>
    /// Dựng toàn bộ nội dung T13 – Tầng 3 "Lõi Cây Mẹ" bằng code (chạy lại được, giữ chỉ số đã chỉnh trong EnemyDefinition):
    /// - Quái: Cung Thủ Rễ (chui đất, trồi chỗ khác, bắn 3 mũi), Mẹ Đẻ Mốc (đứng yên, 6 s đẻ 2 Slime Mốc, tối đa 4).
    /// - Mối nguy: bẫy rễ đâm (vòng đỏ 0,9 s, trúng cả quái), vũng nhựa (chậm 40%).
    /// - Boss Trái Tim Mốc (BT 3 phase): rễ đâm theo hàng → triệu hồi + đạn mốc xoắn ốc → vòng mốc co dần, đòn nhanh gấp đôi.
    /// - 16 phòng mẫu F3 dùng lại bố cục Tầng 2 (chốt 28/11/2026) với bộ đồ vật Lõi Cây; FLR_Floor3 (máu ×2,3, sát thương ×1,6).
    /// - Scene Dungeon: thêm Tầng 3, tầng cuối = 3. Scene thử Sandbox_Boss_Heart.
    /// </summary>
    public static class Floor3ContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string EnemyModels = Root + "Art/Models/Enemies/";
        private const string EnvModels = Root + "Art/Models/Environment/";
        private const string PrefabDir = Root + "Prefabs/Enemies/";
        private const string HazardDir = Root + "Prefabs/Hazards/";
        private const string FxDir = Root + "Prefabs/FX/";
        public const string Floor3Path = Root + "Data/Floors/FLR_Floor3.asset";
        public const string HeartScene = Root + "Scenes/Sandbox_Boss_Heart.unity";

        private static Material s_ground, s_wall, s_sap;
        private static GameObject s_telegraph, s_trap;

        [MenuItem("Mushroom Hollow/Floor 3/Build Floor 3 (Mother Tree Core)")]
        public static void BuildMenu() => Debug.Log("[Floor3ContentBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            foreach (string d in new[] { PrefabDir, HazardDir, FxDir }) Directory.CreateDirectory(d);
            var log = new System.Text.StringBuilder();
            R.LoadMaterials();

            // ---------- Vật liệu ----------
            s_ground = R.Lit("M_Core_Ground", F2.Hex("#3A2320"));
            s_wall = R.Lit("M_Core_Wall", F2.Hex("#2E1E30"));
            s_sap = R.Lit("M_Core_Sap", F2.Hex("#C8731F"), emissive: F2.Hex("#4A2408"));
            s_sap.SetFloat("_Smoothness", 0.75f);
            Material ring = B.UnlitTransparent("M_FX_MoldRing", new Color(0.32f, 0.12f, 0.38f, 0.8f));
            Material dirt = B.UnlitTransparent("M_FX_DirtMarker", new Color(0.55f, 0.35f, 0.2f, 1f));
            Material orb = B.LitEmissive("M_FX_MoldOrb", F2.Hex("#7A4E8C"), new Color(0.9f, 0.3f, 1.2f));
            Material arrow = B.LitEmissive("M_FX_RootArrow", F2.Hex("#6B4A35"), new Color(0.6f, 1.2f, 0.4f));
            Material particle = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/M_FX_SporeParticle.mat");

            // ---------- Hiệu ứng ----------
            s_telegraph = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_Telegraph_Circle.prefab");
            GameObject spawnBurst = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_SporeBurst.prefab");
            GameObject dirtMarker = BuildMarker("PF_FX_DirtMarker", dirt, new Color(0.55f, 0.35f, 0.2f, 0.3f), new Color(0.55f, 0.35f, 0.2f, 0.6f));
            EnemyProjectile arrowPrefab = F2.BuildProjectile("PF_Projectile_RootArrow", arrow, 0.2f, 0.3f, 0f, PrimitiveType.Cube);
            EnemyProjectile orbPrefab = F2.BuildProjectile("PF_Projectile_MoldOrb", orb, 0.3f, 0.45f, 0f, PrimitiveType.Sphere);
            GameObject moldBurst = F2.Burst("PF_FX_MoldBurst", particle, new Color(0.6f, 0.3f, 0.7f, 0.9f), new Color(0.9f, 0.5f, 0.3f, 0.8f), 30);
            log.AppendLine("FX: vòng đất trồi lên, mũi tên rễ, đạn mốc, bụi mốc");

            // ---------- Mối nguy ----------
            s_trap = BuildRootSpike("PF_Hazard_RootSpikeTrap", repeat: 4f, hitsEnemies: true);
            RootSpike pooledSpike = BuildRootSpike("PF_Hazard_RootSpike_Pooled", repeat: 0f, hitsEnemies: false).GetComponent<RootSpike>();
            log.AppendLine("Mối nguy: bẫy rễ đâm (đặt sẵn + boss), vũng nhựa");

            // ---------- Quái ----------
            EnemyDefinition archerDef = F2.Definition("ENM_RootArcher", "enemy.root_archer", d =>
            {
                B.Set(d, "_role", (int)EnemyRole.Ranged); B.Set(d, "_budgetCost", 4);
                B.Set(d, "_maxHealth", 55); B.Set(d, "_damage", 14f); B.Set(d, "_moveSpeed", 2.8f);
                B.Set(d, "_detectionRadius", 13f); B.Set(d, "_attackRange", 11f); B.Set(d, "_preferredRange", 7f);
                B.Set(d, "_attackCooldown", 1.6f); B.Set(d, "_knockbackResistance", 0.2f); B.Set(d, "_goldDrop", new Vector2Int(2, 5));
            });
            EnemyDefinition motherDef = F2.Definition("ENM_MotherMold", "enemy.mother_mold", d =>
            {
                B.Set(d, "_role", (int)EnemyRole.Support); B.Set(d, "_budgetCost", 5);
                B.Set(d, "_maxHealth", 100); B.Set(d, "_damage", 0f); B.Set(d, "_moveSpeed", 0f);
                B.Set(d, "_detectionRadius", 12f); B.Set(d, "_attackRange", 0.5f); B.Set(d, "_attackCooldown", 1f);
                B.Set(d, "_knockbackResistance", 1f); B.Set(d, "_goldDrop", new Vector2Int(3, 6));
            });
            F2.SetPrefab(archerDef, BuildArcher(archerDef, spawnBurst, arrowPrefab, dirtMarker));
            F2.SetPrefab(motherDef, BuildMother(motherDef, spawnBurst));
            log.AppendLine("Quái: Cung Thủ Rễ, Mẹ Đẻ Mốc");

            // ---------- Boss ----------
            GameObject heart = BuildHeart(pooledSpike, orbPrefab, ring, moldBurst);
            log.AppendLine("Boss: " + heart.name);

            // ---------- Phòng mẫu + cấu hình tầng ----------
            var theme = new R.Theme
            {
                Prefix = "F3",
                PrefabDir = Root + "Prefabs/Rooms/Floor3/",
                NavDir = Root + "Prefabs/Rooms/Floor3/NavMesh/",
                DataDir = Root + "Data/Rooms/Floor3/",
                Ground = s_ground,
                Wall = s_wall,
                Border = CoreBorder,
            };
            List<RoomTemplate> templates = R.BuildTemplates(theme, F2.Specs(CoreKit(heart)));
            var enemies = new[]
            {
                archerDef, motherDef,
                AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Root + "Data/Enemies/ENM_SlimeMold.asset"),
                AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Root + "Data/Enemies/ENM_Beetle.asset"),
                AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Root + "Data/Enemies/ENM_Bat.asset"),
            };
            FloorConfig cfg = FillFloorConfig(templates, enemies);
            F2.RefreshDatabase();
            AssetDatabase.SaveAssets();
            log.AppendLine($"{templates.Count} phòng mẫu Tầng 3 → {theme.PrefabDir}; {cfg.name}");

            log.AppendLine(F2.SetDungeonFloor(3, Floor3Path));
            log.AppendLine(F2.BuildBossSandbox(HeartScene, PrefabDir + "PF_Boss_HeartOfMold.prefab", "M_Core_Ground", "M_Core_Wall"));
            return log.ToString();
        }

        // ================= Quái =================

        private static GameObject BuildArcher(EnemyDefinition def, GameObject burst, EnemyProjectile arrow, GameObject marker)
        {
            GameObject root = B.EnemyRoot("PF_Enemy_RootArcher", def, radius: 0.4f, height: 1.6f, burst);
            Transform visual = B.Visual(root, EnemyModels + "SM_RootArcher.fbx", 1.15f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.03f);
            B.Set(ev, "_hopFrequency", 2.6f);
            B.Set(ev, "_telegraphScale", new Vector3(-0.05f, 0.1f, -0.05f)); // giương cung: vươn cao
            B.Hurtbox(root, new Vector3(0f, 0.8f, 0f), 0.55f);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0.45f, 1.0f, 0.4f);
            var attack = root.AddComponent<RootArcherAttack>();
            B.Set(attack, "_arrowPrefab", arrow);
            B.Set(attack, "_markerPrefab", marker);
            B.Set(attack, "_muzzle", muzzle);
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        private static GameObject BuildMother(EnemyDefinition def, GameObject burst)
        {
            GameObject root = B.EnemyRoot("PF_Enemy_MotherMold", def, radius: 0.9f, height: 1.8f, burst);
            Transform visual = B.Visual(root, EnemyModels + "SM_MotherMold.fbx", 1f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0f);
            B.Set(ev, "_idleBreath", 0.06f);
            B.Set(ev, "_hopFrequency", 1.2f);
            B.Set(ev, "_telegraphScale", new Vector3(0.25f, 0.2f, 0.25f)); // phồng lên trước khi đẻ
            B.Hurtbox(root, new Vector3(0f, 0.9f, 0f), 1.0f);
            var brood = root.AddComponent<MotherMoldBrood>();
            B.Set(brood, "_childPrefab", AssetDatabase.LoadAssetAtPath<EnemyBrain>(PrefabDir + "PF_Enemy_SlimeMold.prefab"));
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        // ================= Mối nguy =================

        private static GameObject BuildRootSpike(string name, float repeat, bool hitsEnemies)
        {
            var root = new GameObject(name);
            var roots = new GameObject("Roots").transform;
            roots.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EnvModels + "SM_F3_RootSpike.fbx"));
            model.transform.SetParent(roots, false);
            roots.localScale = new Vector3(1f, 0.01f, 1f);
            var spike = root.AddComponent<RootSpike>();
            B.Set(spike, "_roots", roots);
            B.Set(spike, "_telegraphPrefab", s_telegraph);
            B.Set(spike, "_repeatInterval", repeat);
            B.Set(spike, "_hitsEnemies", hitsEnemies);
            return B.Save(root, HazardDir + name + ".prefab");
        }

        private static void SapZone(Transform parent, Vector3 pos, Vector2 size, float yaw)
        {
            var go = new GameObject("SapPuddle");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var zone = go.AddComponent<SapPuddle>();
            var so = new SerializedObject(zone);
            so.FindProperty("_size").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
            var sap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(sap.GetComponent<Collider>());
            sap.name = "Sap";
            sap.transform.SetParent(go.transform, false);
            sap.transform.localPosition = Vector3.up * 0.015f;
            sap.transform.localScale = new Vector3(size.x, 0.03f, size.y);
            sap.GetComponent<MeshRenderer>().sharedMaterial = s_sap;
            sap.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ================= Boss =================

        private static GameObject BuildHeart(RootSpike spike, EnemyProjectile orb, Material ringMat, GameObject burst)
        {
            var root = new GameObject("PF_Boss_HeartOfMold") { layer = PhysicsLayers.Enemy };
            var health = root.AddComponent<Health>();
            B.Set(health, "_team", (int)Team.Enemy);
            B.Set(health, "_maxHealth", 2800);
            root.AddComponent<Invulnerability>();
            root.AddComponent<StatusEffectHandler>();
            var perception = root.AddComponent<Perception>();
            B.Set(perception, "_detectionRadius", 40f);
            B.Set(perception, "_reselectInterval", 8f);
            B.Set(perception, "_eyeHeight", 2f);
            Transform visual = B.Visual(root, EnemyModels + "SM_HeartOfMold.fbx", 1.5f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0f);
            B.Set(ev, "_idleBreath", 0.05f);
            B.Set(ev, "_hopFrequency", 1.3f); // nhịp đập
            B.Set(ev, "_telegraphScale", new Vector3(0.12f, 0.1f, 0.12f));
            B.Hurtbox(root, new Vector3(0f, 2.4f, 0f), 2.5f);
            root.AddComponent<HitFlash>();

            // Thân đặc: người chơi không đi xuyên qua tim; quái triệu hồi đi vòng (Obstacle Carve).
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.radius = 2f;
            capsule.height = 4.8f;
            capsule.center = new Vector3(0f, 2.4f, 0f);
            var obstacle = body.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.radius = 2.1f;
            obstacle.height = 4.8f;
            obstacle.center = new Vector3(0f, 2.4f, 0f);
            obstacle.carving = true;

            var ringGo = new GameObject("MoldRing", typeof(MeshFilter), typeof(MeshRenderer));
            ringGo.transform.SetParent(root.transform, false);
            ringGo.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
            var moldRing = ringGo.AddComponent<MoldRing>();
            ringGo.SetActive(false);

            var boss = root.AddComponent<HeartOfMoldBoss>();
            B.Set(boss, "_visualRoot", visual);
            B.Set(boss, "_spikePrefab", spike);
            B.Set(boss, "_orbPrefab", orb);
            B.Set(boss, "_ring", moldRing);
            B.Set(boss, "_summonVfx", burst);
            var so = new SerializedObject(boss);
            SerializedProperty summons = so.FindProperty("_summons");
            string[] names = { "PF_Enemy_SlimeMold", "PF_Enemy_SporeShooter", "PF_Enemy_Bat", "PF_Enemy_CrystalMage" };
            summons.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                summons.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<EnemyBrain>(PrefabDir + names[i] + ".prefab");
            so.ApplyModifiedPropertiesWithoutUndo();
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        // ================= Phòng mẫu =================

        /// <summary>Bộ đồ vật Lõi Cây: bẫy rễ thay pha lê nổ, vũng nhựa thay sàn băng, cây trơ cành thay cột, bụi/rễ thay cụm pha lê.</summary>
        private static F2.RoomKit CoreKit(GameObject heart) => new()
        {
            HazardFn = (r, p) =>
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(s_trap);
                go.transform.SetParent(r, false);
                go.transform.localPosition = p;
                go.transform.localRotation = Quaternion.Euler(0f, R.StableHash(p.ToString()) % 360, 0f);
            },
            ZoneFn = SapZone,
            PillarFn = (r, p, scale) => F2.Decor(r, "SM_F3_Tree_Bare_A", p, R.StableHash(p.ToString()) % 360, scale * 1.6f, collider: new Vector3(0.5f, 2.8f, 0.5f)),
            ClusterFn = (r, p, yaw, scale, solid) =>
            {
                if (solid) F2.Decor(r, "SM_F3_Tree_Bare_B", p, yaw, scale * 1.1f, collider: new Vector3(0.45f, 3f, 0.45f));
                else F2.Decor(r, "SM_F3_Bush_B", p, yaw, scale * 1.3f);
            },
            RubbleFn = (r, p, yaw) => F2.Decor(r, "SM_F2_Rock_Large_B", p, yaw, 1f, collider: new Vector3(2.3f, 2.2f, 2.3f)),
            ShardFn = (r, p, yaw) => F2.Decor(r, "SM_F3_RootSpike", p, yaw, 0.6f),
            LightColor = new Color(1f, 0.55f, 0.3f),
            Boss = heart,
        };

        /// <summary>Viền ngoài tường: cây trơ cành, bụi, cỏ, rễ nhọn; chừa khoảng trống trước 4 cửa.</summary>
        private static void CoreBorder(Transform root, float s, int seed)
        {
            var decor = new GameObject("CoreDecor").transform;
            decor.SetParent(root, false);
            string[] models = { "SM_F3_Tree_Bare_A", "SM_F3_Tree_Bare_B", "SM_F3_Tree_Bare_A", "SM_F3_Bush_B", "SM_F3_RootSpike" }; // không dùng cây thông xanh: lạc tông lõi mốc
            var rng = new System.Random(seed);
            float ring = s * 0.5f + 2.4f;
            int count = Mathf.RoundToInt(s * 1.0f);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = R.PerimeterPoint(i / (float)count, ring);
                if (Mathf.Abs(p.x) < R.DoorWidth + 1.5f || Mathf.Abs(p.z) < R.DoorWidth + 1.5f) continue;
                p += new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 1.2f;
                string m = models[rng.Next(models.Length)];
                float scale = m.Contains("Tree") ? 1.1f + (float)rng.NextDouble() * 0.6f : 1.2f + (float)rng.NextDouble() * 0.6f;
                F2.Decor(decor, m, p, (float)rng.NextDouble() * 360f, scale);
            }
            float c = s * 0.5f - 0.7f;
            foreach (Vector3 corner in new[] { new Vector3(-c, 0f, c), new Vector3(c, 0f, c), new Vector3(-c, 0f, -c), new Vector3(c, 0f, -c) })
                F2.Decor(decor, "SM_F3_Grass", corner, (float)rng.NextDouble() * 360f, 1.4f);
        }

        // ================= Cấu hình tầng =================

        private static FloorConfig FillFloorConfig(List<RoomTemplate> templates, EnemyDefinition[] enemies)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(Floor3Path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<FloorConfig>();
                AssetDatabase.CreateAsset(cfg, Floor3Path);
                B.Set(cfg, "_id", "floor.3");
                B.Set(cfg, "_waveBudget", 16);
                B.Set(cfg, "_enemyHealthMultiplier", 2.3f);
                B.Set(cfg, "_enemyDamageMultiplier", 1.6f);
            }
            B.Set(cfg, "_displayName", "Lõi Cây Mẹ");
            B.Set(cfg, "_corridorFloor", s_ground);
            B.Set(cfg, "_corridorWall", s_wall);
            B.Set(cfg, "_overrideLighting", true);
            B.Set(cfg, "_sunColor", new Color(1f, 0.62f, 0.45f));
            B.Set(cfg, "_sunIntensity", 0.7f);
            B.Set(cfg, "_ambientColor", new Color(0.3f, 0.15f, 0.17f));
            var so = new SerializedObject(cfg);
            SerializedProperty t = so.FindProperty("_templates");
            t.arraySize = templates.Count;
            for (int i = 0; i < templates.Count; i++) t.GetArrayElementAtIndex(i).objectReferenceValue = templates[i];
            SerializedProperty e = so.FindProperty("_enemies");
            enemies = enemies.Where(x => x != null).ToArray();
            e.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++) e.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            RoomTemplate boss = templates.First(x => x.Type == RoomType.Boss);
            B.Set(boss, "_wavesMin", 0);
            B.Set(boss, "_wavesMax", 0);
            EditorUtility.SetDirty(boss);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static GameObject BuildMarker(string name, Material mat, Color area, Color fill)
        {
            var root = new GameObject(name);
            var t = root.AddComponent<GroundTelegraph>();
            B.Set(t, "_area", F2.Disc(root.transform, "Area", mat, area));
            B.Set(t, "_fill", F2.Disc(root.transform, "Fill", mat, fill));
            return B.Save(root, FxDir + name + ".prefab");
        }
    }
}
