using System.Collections.Generic;
using System.IO;
using System.Linq;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Attacks;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Hazards;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Rewards;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using B = MushroomHollow.Editor.Enemies.EnemyContentBuilder;
using R = MushroomHollow.Editor.Dungeon.RoomTemplateBuilder;

namespace MushroomHollow.Editor.Floor2
{
    /// <summary>
    /// Dựng toàn bộ nội dung T12 – Tầng 2 "Hang Pha Lê" bằng code (chạy lại được, ghi đè prefab nhưng giữ chỉ số đã chỉnh trong EnemyDefinition):
    /// - Quái: Dơi Đêm (nhóm 3, bổ nhào), Pháp Sư Pha Lê (khiên 40 cho đồng minh), Golem Đá Nhỏ (sóng chấn hình nón).
    /// - Mối nguy: pha lê nổ (bị đánh → 1 s → nổ 3 m trúng cả quái), sàn trơn.
    /// - Boss Nhện Pha Lê (BT 3 phase) + pha lê rơi + tia sáng quét.
    /// - 15 phòng mẫu F2 (khối thô màu hang + model KayKit/tự dựng đã ép palette), FLR_Floor2 (hệ số ×1,6 máu / ×1,3 sát thương).
    /// - Scene Dungeon: FloorManager dùng FLR_Floor1 → FLR_Floor2, tầng cuối = 2. Scene thử Sandbox_Boss_Spider.
    /// </summary>
    public static class Floor2ContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string EnemyModels = Root + "Art/Models/Enemies/";
        private const string EnvModels = Root + "Art/Models/Environment/";
        private const string PrefabDir = Root + "Prefabs/Enemies/";
        private const string HazardDir = Root + "Prefabs/Hazards/";
        private const string FxDir = Root + "Prefabs/FX/";
        private const string DefDir = Root + "Data/Enemies/";
        private const string FloorDir = Root + "Data/Floors/";
        private const string Floor1Path = FloorDir + "FLR_Floor1.asset";
        public const string Floor2Path = FloorDir + "FLR_Floor2.asset";
        private const string DbPath = Root + "Resources/GameDatabase.asset";
        private const string DungeonScene = Root + "Scenes/Dungeon.unity";
        public const string SpiderScene = Root + "Scenes/Sandbox_Boss_Spider.unity";

        private static Material s_caveGround, s_caveWall, s_caveObstacle, s_ice, s_glow;
        private static GameObject s_telegraph, s_explosive, s_burstCrystal;

        [MenuItem("Mushroom Hollow/Floor 2/Build Floor 2 (Crystal Cave)")]
        public static void BuildMenu() => Debug.Log("[Floor2ContentBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            foreach (string d in new[] { PrefabDir, HazardDir, FxDir, DefDir, FloorDir }) Directory.CreateDirectory(d);
            var log = new System.Text.StringBuilder();
            R.LoadMaterials();

            // ---------- Vật liệu ----------
            s_caveGround = R.Lit("M_Cave_Ground", Hex("#2F3550"));
            s_caveWall = R.Lit("M_Cave_Wall", Hex("#3E3858"));
            s_caveObstacle = R.Lit("M_Cave_Obstacle", Hex("#4C5676"));
            s_ice = R.Lit("M_Cave_Ice", Hex("#A9D8F5"), emissive: Hex("#1E3A55"));
            s_ice.SetFloat("_Smoothness", 0.85f);
            s_glow = R.Lit("M_Cave_CrystalGlow", Hex("#8FC6F2"), emissive: new Color(0.35f, 0.65f, 1.4f));
            Material telegraph = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/M_FX_Telegraph.mat");
            Material ally = B.UnlitTransparent("M_FX_AllyMarker", new Color(0.45f, 0.8f, 1f, 1f));
            Material bubble = B.UnlitTransparent("M_FX_ShieldBubble", new Color(0.55f, 0.8f, 1f, 0.35f));
            Material beam = B.UnlitTransparent("M_FX_CrystalBeam", new Color(0.75f, 0.9f, 1f, 0.9f));
            Material web = B.LitEmissive("M_FX_Web", new Color(0.92f, 0.94f, 1f), new Color(0.5f, 0.55f, 0.7f));
            Material shard = B.LitEmissive("M_FX_CrystalShardProjectile", Hex("#9B6BE0"), new Color(0.7f, 0.4f, 1.6f));
            Material particle = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/M_FX_SporeParticle.mat");

            // ---------- Hiệu ứng ----------
            s_telegraph = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_Telegraph_Circle.prefab");
            GameObject spawnBurst = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_SporeBurst.prefab");
            GameObject cone = BuildCone(telegraph);
            GameObject allyMarker = BuildAllyMarker(ally);
            ShieldBubble bubblePrefab = BuildBubble(bubble);
            s_burstCrystal = Burst("PF_FX_CrystalBurst", particle, new Color(0.75f, 0.9f, 1f, 0.95f), new Color(0.65f, 0.45f, 1f, 0.9f), 36);
            GameObject dust = Burst("PF_FX_RockDust", particle, new Color(0.62f, 0.62f, 0.66f, 0.9f), new Color(0.45f, 0.45f, 0.5f, 0.8f), 30);
            EnemyProjectile shardPrefab = BuildProjectile("PF_Projectile_CrystalShard", shard, 0.22f, 0.3f, 0f, PrimitiveType.Cube);
            EnemyProjectile webPrefab = BuildProjectile("PF_Projectile_Web", web, 0.35f, 0.5f, 0.4f, PrimitiveType.Sphere);
            log.AppendLine("FX: nón báo trước, vòng đồng minh, bong bóng khiên, bụi pha lê/đá, mảnh pha lê, tơ nhện");

            // ---------- Mối nguy ----------
            s_explosive = BuildExplosiveCrystal("PF_Hazard_ExplodingCrystal", pooled: false);
            ExplodingCrystal pooledCrystal = BuildExplosiveCrystal("PF_Hazard_ExplodingCrystal_Pooled", pooled: true).GetComponent<ExplodingCrystal>();
            log.AppendLine("Mối nguy: pha lê nổ (đặt sẵn + boss mọc), sàn trơn");

            // ---------- Quái ----------
            EnemyDefinition batDef = Definition("ENM_Bat", "enemy.bat", d =>
            {
                B.Set(d, "_role", (int)EnemyRole.Rusher); B.Set(d, "_budgetCost", 4); B.Set(d, "_groupSize", 3);
                B.Set(d, "_maxHealth", 35); B.Set(d, "_damage", 9f); B.Set(d, "_moveSpeed", 4.2f);
                B.Set(d, "_detectionRadius", 12f); B.Set(d, "_attackRange", 6f); B.Set(d, "_attackCooldown", 1.8f);
                B.Set(d, "_goldDrop", new Vector2Int(0, 2));
            });
            EnemyDefinition mageDef = Definition("ENM_CrystalMage", "enemy.crystal_mage", d =>
            {
                B.Set(d, "_role", (int)EnemyRole.Support); B.Set(d, "_budgetCost", 4);
                B.Set(d, "_maxHealth", 60); B.Set(d, "_damage", 6f); B.Set(d, "_moveSpeed", 2.4f);
                B.Set(d, "_detectionRadius", 12f); B.Set(d, "_attackRange", 9f); B.Set(d, "_preferredRange", 6.5f);
                B.Set(d, "_attackCooldown", 1.4f); B.Set(d, "_knockbackResistance", 0.1f); B.Set(d, "_goldDrop", new Vector2Int(2, 5));
            });
            EnemyDefinition golemDef = Definition("ENM_Golem", "enemy.golem", d =>
            {
                B.Set(d, "_role", (int)EnemyRole.Tank); B.Set(d, "_budgetCost", 5);
                B.Set(d, "_maxHealth", 140); B.Set(d, "_damage", 18f); B.Set(d, "_moveSpeed", 1.9f);
                B.Set(d, "_detectionRadius", 10f); B.Set(d, "_attackRange", 4f); B.Set(d, "_attackCooldown", 2.2f);
                B.Set(d, "_knockbackResistance", 0.85f); B.Set(d, "_goldDrop", new Vector2Int(3, 6));
            });
            SetPrefab(batDef, BuildBat(batDef, spawnBurst));
            SetPrefab(mageDef, BuildMage(mageDef, spawnBurst, bubblePrefab, allyMarker, shardPrefab));
            SetPrefab(golemDef, BuildGolem(golemDef, spawnBurst, cone, dust));
            log.AppendLine("Quái: Dơi Đêm, Pháp Sư Pha Lê, Golem Đá Nhỏ");

            // ---------- Boss ----------
            FallingCrystal falling = BuildFallingCrystal();
            SweepBeam sweep = BuildBeam(beam);
            GameObject spider = BuildSpider(cone, webPrefab, pooledCrystal, falling, sweep);
            log.AppendLine("Boss: " + spider.name);

            // ---------- Phòng mẫu + cấu hình tầng ----------
            var theme = new R.Theme
            {
                Prefix = "F2",
                PrefabDir = Root + "Prefabs/Rooms/Floor2/",
                NavDir = Root + "Prefabs/Rooms/Floor2/NavMesh/",
                DataDir = Root + "Data/Rooms/Floor2/",
                Ground = s_caveGround,
                Wall = s_caveWall,
                Border = CaveBorder,
            };
            List<RoomTemplate> templates = R.BuildTemplates(theme, Specs(CrystalKit(spider)));
            FloorConfig cfg = FillFloorConfig(templates, new[] { batDef, mageDef, golemDef });
            RefreshDatabase();
            AssetDatabase.SaveAssets();
            log.AppendLine($"{templates.Count} phòng mẫu Tầng 2 → {theme.PrefabDir}; {cfg.name}");

            log.AppendLine(SetDungeonFloor(2, Floor2Path));
            log.AppendLine(BuildBossSandbox(SpiderScene, PrefabDir + "PF_Boss_CrystalSpider.prefab", "M_Cave_Ground", "M_Cave_Wall"));
            return log.ToString();
        }

        // ================= Quái =================

        private static GameObject BuildBat(EnemyDefinition def, GameObject burst)
        {
            GameObject root = B.EnemyRoot("PF_Enemy_Bat", def, radius: 0.35f, height: 1.6f, burst);
            Transform visual = B.Visual(root, EnemyModels + "SM_Bat.fbx", 1.15f);
            visual.localPosition = new Vector3(0f, 1.15f, 0f); // bay lơ lửng
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.12f);
            B.Set(ev, "_hopFrequency", 4.5f);
            B.Set(ev, "_idleBreath", 0.08f);
            B.Set(ev, "_telegraphScale", new Vector3(0.25f, 0.2f, 0.25f));
            B.Hurtbox(root, new Vector3(0f, 1.0f, 0f), 0.5f);

            var hitGo = new GameObject("DiveHitbox") { layer = PhysicsLayers.EnemyHitbox };
            hitGo.transform.SetParent(root.transform, false);
            var hitbox = hitGo.AddComponent<Hitbox>();
            B.Set(hitbox, "_localCenter", new Vector3(0f, 0.8f, 0.2f));
            B.Set(hitbox, "_radius", 0.8f);
            B.Set(hitbox, "_arcAngle", 360f);
            B.Set(hitbox, "_targetLayers", (LayerMask)PhysicsLayers.PlayerHurtboxMask);

            var dive = root.AddComponent<BatDiveAttack>();
            B.Set(dive, "_hitbox", hitbox);
            B.Set(dive, "_telegraphPrefab", s_telegraph);
            root.AddComponent<BatFlight>();
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        private static GameObject BuildMage(EnemyDefinition def, GameObject burst, ShieldBubble bubble, GameObject marker, EnemyProjectile shard)
        {
            GameObject root = B.EnemyRoot("PF_Enemy_CrystalMage", def, radius: 0.4f, height: 1.5f, burst);
            Transform visual = B.Visual(root, EnemyModels + "SM_CrystalMage.fbx", 1.05f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.03f);
            B.Set(ev, "_hopFrequency", 2f);
            B.Set(ev, "_telegraphScale", new Vector3(0.12f, 0.12f, 0.12f));
            B.Hurtbox(root, new Vector3(0f, 0.75f, 0f), 0.55f);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0.35f, 1.3f, 0.3f);
            var attack = root.AddComponent<CrystalShieldAttack>();
            B.Set(attack, "_bubblePrefab", bubble);
            B.Set(attack, "_allyMarkerPrefab", marker);
            B.Set(attack, "_shardPrefab", shard);
            B.Set(attack, "_muzzle", muzzle);
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        private static GameObject BuildGolem(EnemyDefinition def, GameObject burst, GameObject cone, GameObject dust)
        {
            GameObject root = B.EnemyRoot("PF_Enemy_Golem", def, radius: 0.75f, height: 1.8f, burst);
            Transform visual = B.Visual(root, EnemyModels + "SM_Golem.fbx", 1.1f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.04f);
            B.Set(ev, "_hopFrequency", 2.2f);
            B.Set(ev, "_referenceSpeed", 1.9f);
            B.Set(ev, "_telegraphScale", new Vector3(0.08f, 0.16f, 0.08f)); // vươn người giơ tay
            B.Hurtbox(root, new Vector3(0f, 0.9f, 0f), 0.85f);
            var slam = root.AddComponent<GolemSlamAttack>();
            B.Set(slam, "_conePrefab", cone);
            B.Set(slam, "_impactVfx", dust);
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        // ================= Mối nguy =================

        private static GameObject BuildExplosiveCrystal(string name, bool pooled)
        {
            var root = new GameObject(name); // lớp Default: chặn người chơi, không bị nướng vào NavMesh của phòng (dùng Obstacle Carve)
            var health = root.AddComponent<Health>();
            B.Set(health, "_team", (int)Team.Neutral);
            B.Set(health, "_maxHealth", 1);
            var solid = root.AddComponent<BoxCollider>();
            solid.size = new Vector3(0.9f, 1.2f, 0.9f);
            solid.center = new Vector3(0f, 0.6f, 0f);
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(1.1f, 1.2f, 1.1f);
            obstacle.center = new Vector3(0f, 0.6f, 0f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EnvModels + "SM_F2_Crystal_Explosive.fbx"));
            model.transform.SetParent(visual, false);
            model.transform.localScale = Vector3.one * 1.25f;
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(visual, false);
            glow.transform.localPosition = Vector3.up * 0.8f;
            glow.type = LightType.Point;
            glow.color = new Color(0.85f, 0.45f, 1f);
            glow.range = 3f;
            glow.intensity = 1.5f;
            glow.shadows = LightShadows.None;

            var hurt = new GameObject("Hurtbox") { layer = PhysicsLayers.EnemyHurtbox };
            hurt.transform.SetParent(root.transform, false);
            var sphere = hurt.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.center = new Vector3(0f, 0.6f, 0f);
            sphere.radius = 0.8f;
            hurt.AddComponent<Hurtbox>();

            var c = root.AddComponent<ExplodingCrystal>();
            B.Set(c, "_visual", visual);
            B.Set(c, "_solid", solid);
            B.Set(c, "_obstacle", obstacle);
            B.Set(c, "_hurtbox", sphere);
            B.Set(c, "_telegraphPrefab", s_telegraph);
            B.Set(c, "_explosionVfx", s_burstCrystal);
            B.Set(c, "_pooled", pooled);
            return B.Save(root, HazardDir + name + ".prefab");
        }

        internal static void IceZone(Transform parent, Vector3 pos, Vector2 size, float yaw = 0f)
        {
            var go = new GameObject("SlipperyZone");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var zone = go.AddComponent<SlipperyZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("_size").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
            var ice = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(ice.GetComponent<Collider>());
            ice.name = "Ice";
            ice.transform.SetParent(go.transform, false);
            ice.transform.localPosition = Vector3.up * 0.015f;
            ice.transform.localScale = new Vector3(size.x, 0.03f, size.y);
            ice.GetComponent<MeshRenderer>().sharedMaterial = s_ice;
            ice.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ================= Boss =================

        private static FallingCrystal BuildFallingCrystal()
        {
            var root = new GameObject("PF_Boss_FallingCrystal");
            var f = root.AddComponent<FallingCrystal>();
            var crystal = new GameObject("Crystal").transform;
            crystal.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EnvModels + "SM_F2_Crystal_Shard.fbx"));
            model.transform.SetParent(crystal, false);
            model.transform.localScale = Vector3.one * 1.3f;
            B.Set(f, "_crystal", crystal);
            B.Set(f, "_telegraphPrefab", s_telegraph);
            B.Set(f, "_shatterVfx", s_burstCrystal);
            return B.Save(root, FxDir + root.name + ".prefab").GetComponent<FallingCrystal>();
        }

        private static SweepBeam BuildBeam(Material mat)
        {
            var root = new GameObject("PF_Boss_SweepBeam");
            var b = root.AddComponent<SweepBeam>();
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.name = "Beam";
            cube.transform.SetParent(root.transform, false);
            var r = cube.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            B.Set(b, "_beam", cube.transform);
            B.Set(b, "_renderer", r);
            return B.Save(root, FxDir + root.name + ".prefab").GetComponent<SweepBeam>();
        }

        private static GameObject BuildSpider(GameObject cone, EnemyProjectile web, ExplodingCrystal crystal, FallingCrystal falling, SweepBeam beam)
        {
            var root = new GameObject("PF_Boss_CrystalSpider") { layer = PhysicsLayers.Enemy };
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 1.4f; agent.height = 1.8f; agent.angularSpeed = 360f; agent.acceleration = 16f;
            agent.enabled = false;
            var health = root.AddComponent<Health>();
            B.Set(health, "_team", (int)Team.Enemy);
            B.Set(health, "_maxHealth", 1600);
            root.AddComponent<Invulnerability>();
            var kb = root.AddComponent<Knockback>();
            B.Set(kb, "_resistance", 1f);
            root.AddComponent<StatusEffectHandler>();
            var perception = root.AddComponent<Perception>();
            B.Set(perception, "_detectionRadius", 40f);
            B.Set(perception, "_reselectInterval", 8f); // co-op: đổi mục tiêu mỗi 8 s
            Transform visual = B.Visual(root, EnemyModels + "SM_CrystalSpider.fbx", 1f);
            var ev = root.AddComponent<EnemyVisual>();
            B.Set(ev, "_root", visual);
            B.Set(ev, "_hopHeight", 0.05f);
            B.Set(ev, "_hopFrequency", 3f);
            B.Set(ev, "_referenceSpeed", 3.4f);
            B.Set(ev, "_telegraphScale", new Vector3(0.12f, -0.18f, 0.12f));
            B.Hurtbox(root, new Vector3(0f, 1.0f, 0.1f), 1.6f);
            root.AddComponent<HitFlash>();
            var boss = root.AddComponent<CrystalSpiderBoss>();
            B.Set(boss, "_visualRoot", visual);
            B.Set(boss, "_hurtboxCollider", root.GetComponentInChildren<Hurtbox>().GetComponent<Collider>());
            B.Set(boss, "_telegraphPrefab", s_telegraph);
            B.Set(boss, "_conePrefab", cone);
            B.Set(boss, "_webPrefab", web);
            B.Set(boss, "_crystalPrefab", crystal);
            B.Set(boss, "_fallingPrefab", falling);
            B.Set(boss, "_beamPrefab", beam);
            return B.Save(root, PrefabDir + root.name + ".prefab");
        }

        // ================= Phòng mẫu =================

        /// <summary>Bố cục 16 phòng mẫu dùng chung cho Tầng 2 và Tầng 3 (chốt T13: Tầng 3 dùng lại bố cục, đổi bộ đồ vật).</summary>
        internal static List<R.Spec> Specs(RoomKit kit)
        {
            var orb = AssetDatabase.LoadAssetAtPath<RewardOrb>(Root + "Prefabs/Pickups/PF_RewardOrb.prefab");
            return new List<R.Spec>
            {
                new() { Name = "Start", Type = RoomType.Start, Size = 12f, Props = (r, s) =>
                {
                    kit.Cluster(r, new Vector3(0f, 0f, s * 0.28f), 0f, 1.6f, true);
                    kit.Light(r, new Vector3(0f, 2.2f, s * 0.28f), 5f);
                } },
                new() { Name = "Combat_Small_A", Type = RoomType.Combat, Size = 12f, WavesMin = 1, WavesMax = 2, Props = (r, s) =>
                {
                    kit.Hazard(r, new Vector3(-2.6f, 0f, 1.8f)); kit.Hazard(r, new Vector3(2.8f, 0f, -1.6f));
                    Rock(r, "SM_F2_Rock_Large_A", new Vector3(0f, 0f, 3f), 1.6f, new Vector3(0.9f, 0.85f, 0.8f));
                } },
                new() { Name = "Combat_Small_B", Type = RoomType.Combat, Size = 12f, WavesMin = 1, WavesMax = 2, Props = (r, s) =>
                {
                    kit.Zone(r, Vector3.zero, new Vector2(5f, 5f), 45f);
                    kit.Hazard(r, new Vector3(3.2f, 0f, 3.2f));
                } },
                new() { Name = "Combat_Small_C", Type = RoomType.Combat, Size = 12f, WavesMin = 1, WavesMax = 2, Props = (r, s) =>
                {
                    kit.Pillar(r, Vector3.zero, 0.7f);
                    kit.Hazard(r, new Vector3(-3f, 0f, -2.5f)); kit.Hazard(r, new Vector3(3f, 0f, 2.5f));
                } },
                new() { Name = "Combat_Small_D", Type = RoomType.Combat, Size = 12f, WavesMin = 1, WavesMax = 2, Props = (r, s) =>
                {
                    Rock(r, "SM_F2_Rock_Small_A", new Vector3(-3f, 0f, 2f), 2f, new Vector3(0.55f, 0.55f, 0.55f));
                    Rock(r, "SM_F2_Rock_Small_A", new Vector3(3f, 0f, -2f), 2f, new Vector3(0.55f, 0.55f, 0.55f));
                    kit.Zone(r, new Vector3(0f, 0f, 0f), new Vector2(8f, 2.2f));
                } },
                new() { Name = "Combat_Large_A", Type = RoomType.Combat, Size = 20f, WavesMin = 2, WavesMax = 3, Props = (r, s) =>
                {
                    foreach (Vector3 p in new[] { new Vector3(-4.5f, 0f, 4.5f), new Vector3(4.5f, 0f, 4.5f), new Vector3(-4.5f, 0f, -4.5f), new Vector3(4.5f, 0f, -4.5f) })
                        kit.Pillar(r, p, 0.6f);
                    kit.Hazard(r, new Vector3(0f, 0f, 6.5f)); kit.Hazard(r, new Vector3(0f, 0f, -6.5f));
                    kit.Hazard(r, new Vector3(6.5f, 0f, 0f)); kit.Hazard(r, new Vector3(-6.5f, 0f, 0f));
                } },
                new() { Name = "Combat_Large_B", Type = RoomType.Combat, Size = 20f, WavesMin = 2, WavesMax = 3, Props = (r, s) =>
                {
                    kit.Zone(r, Vector3.zero, new Vector2(10f, 6f));
                    Rock(r, "SM_F2_Rock_Large_B", new Vector3(-6.5f, 0f, 5.5f), 0.9f, new Vector3(2.3f, 2.2f, 2.3f));
                    Rock(r, "SM_F2_Rock_Large_B", new Vector3(6.5f, 0f, -5.5f), 0.9f, new Vector3(2.3f, 2.2f, 2.3f));
                    kit.Hazard(r, new Vector3(6f, 0f, 5f)); kit.Hazard(r, new Vector3(-6f, 0f, -5f));
                } },
                new() { Name = "Combat_Large_C", Type = RoomType.Combat, Size = 20f, WavesMin = 2, WavesMax = 3, Props = (r, s) =>
                {
                    kit.Rubble(r, new Vector3(-3.5f, 0f, 2.5f), 0f);
                    kit.Rubble(r, new Vector3(3.5f, 0f, -2.5f), 180f);
                    kit.Hazard(r, new Vector3(0f, 0f, 0f)); kit.Hazard(r, new Vector3(-5.5f, 0f, -4.5f)); kit.Hazard(r, new Vector3(5.5f, 0f, 4.5f));
                    kit.Zone(r, new Vector3(-5f, 0f, -5.5f), new Vector2(4f, 3f));
                } },
                new() { Name = "Combat_Large_D", Type = RoomType.Combat, Size = 20f, WavesMin = 2, WavesMax = 3, Props = (r, s) =>
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                        kit.Cluster(r, new Vector3(Mathf.Cos(a) * 5.5f, 0f, Mathf.Sin(a) * 5.5f), i * 47f, 1.1f, true);
                    }
                    kit.Zone(r, new Vector3(0f, 0f, 0f), new Vector2(4f, 4f));
                    kit.Light(r, new Vector3(0f, 2.5f, 0f), 7f);
                } },
                new() { Name = "Elite_A", Type = RoomType.Elite, Size = 20f, WavesMin = 2, WavesMax = 2, Budget = 1.5f, Props = (r, s) => CornerClusters(kit, r, s, 4f) },
                new() { Name = "Elite_B", Type = RoomType.Elite, Size = 20f, WavesMin = 2, WavesMax = 2, Budget = 1.5f, Props = (r, s) =>
                {
                    CornerClusters(kit, r, s, 3.5f);
                    kit.Zone(r, new Vector3(0f, 0f, 6.8f), new Vector2(12f, 2f));
                    kit.Zone(r, new Vector3(0f, 0f, -6.8f), new Vector2(12f, 2f));
                } },
                new() { Name = "Boss", Type = RoomType.Boss, Size = 24f, Props = (r, s) =>
                {
                    CornerClusters(kit, r, s, 3f);
                    kit.Light(r, new Vector3(0f, 4f, 0f), 12f);
                    var enc = new GameObject("BossEncounter");
                    enc.transform.SetParent(r.parent, false);
                    enc.transform.localPosition = new Vector3(0f, 0f, 2f);
                    var e = enc.AddComponent<BossEncounter>();
                    B.Set(e, "_bossPrefab", kit.Boss);
                    B.Set(e, "_spawnPoint", enc.transform);
                } },
                new() { Name = "Chest", Type = RoomType.Chest, Size = 12f, Props = (r, s) =>
                    R.Model(r, "Assets/ThirdParty/KayKit/KayKit_Dungeon_Pack_1.1_FREE/Assets/fbx(unity)/chest.fbx", Vector3.zero, 180f, 1f, collider: new Vector3(1.7f, 1.3f, 1.45f)) },
                new() { Name = "Shop", Type = RoomType.Shop, Size = 12f, Props = (r, s) =>
                {
                    string dungeon = "Assets/ThirdParty/KayKit/KayKit_Dungeon_Pack_1.1_FREE/Assets/fbx(unity)/";
                    R.Model(r, dungeon + "table_medium.fbx", new Vector3(0f, 0f, 2f), 0f, 1f, collider: new Vector3(2f, 1f, 2f));
                    kit.Cluster(r, new Vector3(-2.4f, 0f, 2.6f), 20f, 0.8f, false);
                    kit.Cluster(r, new Vector3(2.4f, 0f, 2.6f), 200f, 0.8f, false);
                    var keeper = new GameObject("ShopKeeper");
                    keeper.transform.SetParent(r.parent, false);
                    keeper.transform.localPosition = new Vector3(0f, 0f, 1f);
                    B.Set(keeper.AddComponent<ShopKeeper>(), "_radius", 2.4f);
                } },
                new() { Name = "Spring", Type = RoomType.Spring, Size = 12f, Props = (r, s) =>
                {
                    var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(pool.GetComponent<Collider>());
                    pool.name = "Spring_Water";
                    pool.transform.SetParent(r, false);
                    pool.transform.localPosition = Vector3.up * 0.02f;
                    pool.transform.localScale = new Vector3(3.5f, 0.02f, 3.5f);
                    pool.GetComponent<MeshRenderer>().sharedMaterial = R.s_water;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        kit.Cluster(r, new Vector3(Mathf.Cos(a) * 2.3f, 0f, Mathf.Sin(a) * 2.3f), i * 60f, 0.55f, false);
                    }
                    var fountain = new GameObject("SpringFountain");
                    fountain.transform.SetParent(r.parent, false);
                    var spring = fountain.AddComponent<SpringFountain>();
                    B.Set(spring, "_radius", 2.6f);
                    B.Set(spring, "_orbPrefab", orb);
                    B.Set(spring, "_water", pool.GetComponent<Renderer>());
                } },
                new() { Name = "Event", Type = RoomType.Event, Size = 12f, Props = (r, s) =>
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f;
                        kit.Shard(r, new Vector3(Mathf.Cos(a) * 2.5f, 0f, Mathf.Sin(a) * 2.5f), i * 72f);
                    }
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(marker.GetComponent<Collider>());
                    marker.name = "Event_Marker";
                    marker.transform.SetParent(r, false);
                    marker.transform.localPosition = Vector3.up * 1.2f;
                    marker.transform.localScale = Vector3.one * 0.7f;
                    marker.GetComponent<MeshRenderer>().sharedMaterial = R.s_portal;
                } },
            };
        }

        private static void Explosive(Transform r, Vector3 pos)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(s_explosive);
            go.transform.SetParent(r, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, R.StableHash(pos.ToString()) % 360, 0f);
        }

        internal static void Rock(Transform r, string model, Vector3 pos, float scale, Vector3 collider) =>
            Decor(r, model, pos, R.StableHash(model + pos) % 360, scale, collider);

        internal static void Decor(Transform r, string model, Vector3 pos, float yaw, float scale, Vector3? collider = null) =>
            R.Model(r, EnvModels + model + ".fbx", pos, yaw, scale, collider);

        private static void CornerClusters(RoomKit kit, Transform r, float s, float inset)
        {
            float c = s * 0.5f - inset;
            foreach (Vector3 p in new[] { new Vector3(-c, 0f, c), new Vector3(c, 0f, c), new Vector3(-c, 0f, -c), new Vector3(c, 0f, -c) })
            {
                kit.Cluster(r, p, R.StableHash(p.ToString()) % 360, 1.3f, true);
                kit.Light(r, p + Vector3.up * 1.6f, 4f);
            }
        }

        internal static void GlowLight(Transform r, Vector3 pos, float range, Color color)
        {
            var l = new GameObject("GlowLight").AddComponent<Light>();
            l.transform.SetParent(r, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = 2.2f;
            l.shadows = LightShadows.None;
        }

        /// <summary>Bộ đồ vật của một tầng: cùng bố cục phòng, khác mối nguy / vật cản / trang trí / boss.</summary>
        internal sealed class RoomKit
        {
            public System.Action<Transform, Vector3> HazardFn;
            public System.Action<Transform, Vector3, Vector2, float> ZoneFn;
            public System.Action<Transform, Vector3, float> PillarFn;
            public System.Action<Transform, Vector3, float, float, bool> ClusterFn;
            public System.Action<Transform, Vector3, float> RubbleFn;
            public System.Action<Transform, Vector3, float> ShardFn;
            public Color LightColor = new(0.55f, 0.75f, 1f);
            public GameObject Boss;

            public void Hazard(Transform r, Vector3 p) => HazardFn(r, p);
            public void Zone(Transform r, Vector3 p, Vector2 size, float yaw = 0f) => ZoneFn(r, p, size, yaw);
            public void Pillar(Transform r, Vector3 p, float scale) => PillarFn(r, p, scale);
            public void Cluster(Transform r, Vector3 p, float yaw, float scale, bool solid) => ClusterFn(r, p, yaw, scale, solid);
            public void Rubble(Transform r, Vector3 p, float yaw) => RubbleFn(r, p, yaw);
            public void Shard(Transform r, Vector3 p, float yaw) => ShardFn(r, p, yaw);
            public void Light(Transform r, Vector3 p, float range) => GlowLight(r, p, range, LightColor);
        }

        private static RoomKit CrystalKit(GameObject spider) => new()
        {
            HazardFn = Explosive,
            ZoneFn = IceZone,
            PillarFn = (r, p, scale) => Decor(r, "SM_F2_Pillar", p, 0f, scale, collider: new Vector3(1.5f, 4f, 1.5f)),
            ClusterFn = (r, p, yaw, scale, solid) => Decor(r, "SM_F2_Crystal_Decor", p, yaw, scale, solid ? new Vector3(1f, 1.4f, 1f) : null),
            RubbleFn = (r, p, yaw) => Decor(r, "SM_F2_Rubble_Half", p, yaw, 0.6f, collider: new Vector3(3.8f, 3.5f, 2.8f)),
            ShardFn = (r, p, yaw) => Decor(r, "SM_F2_Crystal_Shard", p, yaw, 0.9f),
            Boss = spider,
        };

        /// <summary>Viền hang bên ngoài tường: đá lớn, cụm pha lê phát sáng, chừa khoảng trống trước 4 cửa.</summary>
        private static void CaveBorder(Transform root, float s, int seed)
        {
            var decor = new GameObject("CaveDecor").transform;
            decor.SetParent(root, false);
            string[] rocks = { "SM_F2_Rock_Large_B", "SM_F2_Rock_Small_B", "SM_F2_Rock_Large_A", "SM_F2_Crystal_Decor" };
            var rng = new System.Random(seed);
            float ring = s * 0.5f + 2.4f;
            int count = Mathf.RoundToInt(s * 0.9f);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = R.PerimeterPoint(i / (float)count, ring);
                if (Mathf.Abs(p.x) < R.DoorWidth + 1.5f || Mathf.Abs(p.z) < R.DoorWidth + 1.5f) continue;
                p += new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 1.2f;
                string m = rocks[rng.Next(rocks.Length)];
                float scale = m == "SM_F2_Crystal_Decor" ? 1.2f + (float)rng.NextDouble() * 0.8f
                    : m == "SM_F2_Rock_Large_A" ? 2.2f + (float)rng.NextDouble() : 0.7f + (float)rng.NextDouble() * 0.4f;
                Decor(decor, m, p, (float)rng.NextDouble() * 360f, scale);
            }
            // Pha lê nhỏ trong góc phòng (không chặn đường).
            float c = s * 0.5f - 0.7f;
            foreach (Vector3 corner in new[] { new Vector3(-c, 0f, c), new Vector3(c, 0f, c), new Vector3(-c, 0f, -c), new Vector3(c, 0f, -c) })
                Decor(decor, "SM_F2_Crystal_Decor", corner, (float)rng.NextDouble() * 360f, 0.6f);
        }

        // ================= Cấu hình tầng, database, scene =================

        private static FloorConfig FillFloorConfig(List<RoomTemplate> templates, EnemyDefinition[] enemies)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(Floor2Path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<FloorConfig>();
                AssetDatabase.CreateAsset(cfg, Floor2Path);
                B.Set(cfg, "_id", "floor.2");
                B.Set(cfg, "_waveBudget", 13);
                B.Set(cfg, "_enemyHealthMultiplier", 1.6f);
                B.Set(cfg, "_enemyDamageMultiplier", 1.3f);
            }
            B.Set(cfg, "_displayName", "Hang Pha Lê");
            B.Set(cfg, "_corridorFloor", s_caveGround);
            B.Set(cfg, "_corridorWall", s_caveWall);
            B.Set(cfg, "_overrideLighting", true);
            B.Set(cfg, "_sunColor", new Color(0.62f, 0.7f, 1f));
            B.Set(cfg, "_sunIntensity", 0.75f);
            B.Set(cfg, "_ambientColor", new Color(0.2f, 0.22f, 0.36f));
            var so = new SerializedObject(cfg);
            SerializedProperty t = so.FindProperty("_templates");
            t.arraySize = templates.Count;
            for (int i = 0; i < templates.Count; i++) t.GetArrayElementAtIndex(i).objectReferenceValue = templates[i];
            SerializedProperty e = so.FindProperty("_enemies");
            e.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++) e.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            // Phòng Boss: trận boss thay cho đợt quái.
            RoomTemplate boss = templates.First(x => x.Type == RoomType.Boss);
            B.Set(boss, "_wavesMin", 0);
            B.Set(boss, "_wavesMax", 0);
            EditorUtility.SetDirty(boss);

            var f1 = AssetDatabase.LoadAssetAtPath<FloorConfig>(Floor1Path);
            if (f1 != null) { B.Set(f1, "_displayName", "Rừng Nấm"); EditorUtility.SetDirty(f1); }
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        internal static void RefreshDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DbPath);
            if (db == null) return;
            var so = new SerializedObject(db);
            SerializedProperty de = so.FindProperty("_enemies");
            var all = AssetDatabase.FindAssets("t:EnemyDefinition", new[] { DefDir })
                .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            de.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) de.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(db);
        }

        /// <summary>
        /// Gắn cấu hình tầng <paramref name="floor"/> vào FloorManager của scene Dungeon (giữ các tầng khác),
        /// tầng cuối của run = số tầng trong danh sách.
        /// </summary>
        internal static string SetDungeonFloor(int floor, string configPath)
        {
            Scene scene = EditorSceneManager.OpenScene(DungeonScene, OpenSceneMode.Single);
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(configPath); // nạp lại sau OpenScene
            var floor1 = AssetDatabase.LoadAssetAtPath<FloorConfig>(Floor1Path);
            FloorManager fm = null;
            foreach (GameObject go in scene.GetRootGameObjects()) if (go.TryGetComponent(out fm)) break;
            if (fm == null) return "Không tìm thấy FloorManager trong " + DungeonScene;
            var so = new SerializedObject(fm);
            SerializedProperty list = so.FindProperty("_floorConfigs");
            if (list.arraySize < floor) list.arraySize = floor;
            if (list.GetArrayElementAtIndex(0).objectReferenceValue == null) list.GetArrayElementAtIndex(0).objectReferenceValue = floor1;
            list.GetArrayElementAtIndex(floor - 1).objectReferenceValue = cfg;
            so.FindProperty("_finalFloor").intValue = list.arraySize;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Dungeon: tầng {floor} = {cfg.name}, run có {list.arraySize} tầng (hạ boss tầng cuối + qua cổng = thắng)";
        }

        /// <summary>Scene thử boss: đấu trường 24 m (vật liệu theo tầng) + trận boss tự bắt đầu khi người chơi lại gần.</summary>
        internal static string BuildBossSandbox(string scenePath, string bossPrefabPath, string groundMat, string wallMat)
        {
            Scene src = EditorSceneManager.OpenScene(Root + "Scenes/Sandbox_Combat.unity", OpenSceneMode.Single);
            EditorSceneManager.SaveScene(src, scenePath, true);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bossPrefabPath);
            var ground = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/" + groundMat + ".mat");
            var wall = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/" + wallMat + ".mat");
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "Environment" || go.name == "Dummies") Object.DestroyImmediate(go);
                else if (go.name == "Player")
                {
                    go.transform.position = new Vector3(0f, 0.05f, -9f);
                    if (go.GetComponent<DebugAutoRevive>() == null) go.AddComponent<DebugAutoRevive>();
                }
            }
            var arena = new GameObject("Arena");
            R.Block(arena.transform, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f), ground);
            R.Block(arena.transform, "Wall_N", new Vector3(0f, 1.1f, 12.5f), new Vector3(26f, 2.2f, 1f), wall);
            R.Block(arena.transform, "Wall_S", new Vector3(0f, 1.1f, -12.5f), new Vector3(26f, 2.2f, 1f), wall);
            R.Block(arena.transform, "Wall_E", new Vector3(12.5f, 1.1f, 0f), new Vector3(1f, 2.2f, 26f), wall);
            R.Block(arena.transform, "Wall_W", new Vector3(-12.5f, 1.1f, 0f), new Vector3(1f, 2.2f, 26f), wall);
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << PhysicsLayers.Environment;
            surface.BuildNavMesh();
            string navDir = scenePath.Replace(".unity", "");
            Directory.CreateDirectory(navDir);
            string navPath = navDir + "/NavMesh-Arena.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(navPath) != null) AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            var encGo = new GameObject("BossEncounter");
            encGo.transform.position = new Vector3(0f, 0f, 2f);
            var enc = encGo.AddComponent<BossEncounter>();
            B.Set(enc, "_bossPrefab", bossPrefab);
            B.Set(enc, "_spawnPoint", encGo.transform);
            B.Set(enc, "_autoStart", true);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(x => x.path == scenePath)) { scenes.Add(new EditorBuildSettingsScene(scenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
            return "Scene " + scenePath;
        }

        // ================= Hiệu ứng (prefab) =================

        private static GameObject BuildCone(Material mat)
        {
            var root = new GameObject("PF_FX_Telegraph_Cone");
            var t = root.AddComponent<ConeTelegraph>();
            B.Set(t, "_area", Disc(root.transform, "Area", mat, new Color(1f, 0.25f, 0.15f, 0.22f)));
            B.Set(t, "_fill", Disc(root.transform, "Fill", mat, new Color(1f, 0.25f, 0.15f, 0.45f)));
            return B.Save(root, FxDir + root.name + ".prefab");
        }

        private static GameObject BuildAllyMarker(Material mat)
        {
            var root = new GameObject("PF_FX_AllyMarker");
            var t = root.AddComponent<GroundTelegraph>();
            B.Set(t, "_area", Disc(root.transform, "Area", mat, new Color(0.45f, 0.8f, 1f, 0.25f)));
            B.Set(t, "_fill", Disc(root.transform, "Fill", mat, new Color(0.45f, 0.8f, 1f, 0.5f)));
            return B.Save(root, FxDir + root.name + ".prefab");
        }

        private static ShieldBubble BuildBubble(Material mat)
        {
            var root = new GameObject("PF_FX_ShieldBubble");
            var b = root.AddComponent<ShieldBubble>();
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.name = "Bubble";
            sphere.transform.SetParent(root.transform, false);
            var r = sphere.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            B.Set(b, "_renderer", r);
            return B.Save(root, FxDir + root.name + ".prefab").GetComponent<ShieldBubble>();
        }

        internal static EnemyProjectile BuildProjectile(string name, Material mat, float radius, float size, float slow, PrimitiveType shape)
        {
            var root = new GameObject(name);
            var p = root.AddComponent<EnemyProjectile>();
            B.Set(p, "_radius", radius);
            B.Set(p, "_impactZonePrefab", null);
            B.Set(p, "_slowOnHit", slow);
            var ball = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.name = "Ball";
            ball.transform.SetParent(root.transform, false);
            ball.transform.localScale = shape == PrimitiveType.Cube ? new Vector3(size * 0.6f, size * 0.6f, size * 1.6f) : Vector3.one * size;
            if (shape == PrimitiveType.Cube) ball.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            ball.GetComponent<MeshRenderer>().sharedMaterial = mat;
            ball.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return B.Save(root, FxDir + name + ".prefab").GetComponent<EnemyProjectile>();
        }

        internal static GameObject Burst(string name, Material mat, Color a, Color b, int count)
        {
            var root = new GameObject(name);
            var vfx = root.AddComponent<PooledVfx>();
            B.Set(vfx, "_lifetime", 1.3f);
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.6f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = root.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return B.Save(root, FxDir + name + ".prefab");
        }

        internal static GroundDisc Disc(Transform parent, string name, Material mat, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = GroundDisc.SharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var disc = go.AddComponent<GroundDisc>();
            B.Set(disc, "_color", color);
            return disc;
        }

        // ================= Tiện ích =================

        internal static EnemyDefinition Definition(string file, string id, System.Action<EnemyDefinition> initialize)
        {
            string path = DefDir + file + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (def != null) return def; // giữ chỉ số đã chỉnh tay
            def = ScriptableObject.CreateInstance<EnemyDefinition>();
            B.Set(def, "_id", id);
            B.Set(def, "_nameKey", id);
            initialize(def);
            AssetDatabase.CreateAsset(def, path);
            return def;
        }

        internal static void SetPrefab(EnemyDefinition def, GameObject prefab)
        {
            B.Set(def, "_prefab", prefab);
            EditorUtility.SetDirty(def);
        }

        internal static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
    }
}
