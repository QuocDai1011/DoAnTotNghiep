using System.Collections.Generic;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Village;
using MushroomHollow.UI.Dialogue;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using B = MushroomHollow.Editor.Enemies.EnemyContentBuilder;
using R = MushroomHollow.Editor.Dungeon.RoomTemplateBuilder;

namespace MushroomHollow.Editor.Village
{
    /// <summary>
    /// Dựng nội dung T14 bằng code: scene Village (Làng Giọt Sương: nhà mũ nấm, 4 NPC, tượng Cây Mẹ chọn lớp, cổng hầm ngục,
    /// đèn + đom đóm), khóa sẵn 4 vật phẩm (Cô Bán Thuốc mở khóa), gắn MetaPlayerBonuses + PotionPouch vào nhân vật,
    /// khung hội thoại vào PF_Core_Services, Build Settings: Village đứng đầu (vào game ở làng).
    /// </summary>
    public static class VillageBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string EnvModels = Root + "Art/Models/Environment/";
        private const string ForestDir = "Assets/ThirdParty/KayKit/KayKit_Forest_Nature_Pack_1.0_FREE/Assets/fbx(unity)/";
        private const string PlayerPrefab = Root + "Prefabs/Player/PF_Player_Base.prefab";
        private const string ServicesPath = Root + "Resources/PF_Core_Services.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        public const string VillageScene = Root + "Scenes/Village.unity";
        public const string DungeonScene = Root + "Scenes/Dungeon.unity";

        /// <summary>
        /// T14 khóa tạm 4 vật phẩm gốc. Từ T15 (đúng GDD): 12 vật phẩm gốc có sẵn, 18 vật phẩm mới phải mở khóa –
        /// trạng thái khóa do ItemContentBuilder đặt, builder này không khóa gì nữa.
        /// </summary>
        public static readonly (string file, int cost)[] LockedItems = System.Array.Empty<(string, int)>();

        [MenuItem("Mushroom Hollow/Village/Build Village + Meta Progress")]
        public static void BuildMenu() => Debug.Log("[VillageBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            var log = new System.Text.StringBuilder();
            R.LoadMaterials();

            // ---------- Vật phẩm khóa sẵn ----------
            foreach (var (file, cost) in LockedItems)
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Root + "Data/Items/" + file + ".asset");
                if (item == null) { log.AppendLine("Không thấy " + file); continue; }
                B.Set(item, "_unlockedByDefault", false);
                B.Set(item, "_unlockCost", cost);
                EditorUtility.SetDirty(item);
            }
            if (LockedItems.Length > 0) log.AppendLine($"Khóa sẵn {LockedItems.Length} vật phẩm (mở ở Cô Bán Thuốc)");

            // ---------- Nhân vật + dịch vụ ----------
            PatchPrefab(PlayerPrefab, root =>
            {
                if (root.GetComponent<MetaPlayerBonuses>() == null) root.AddComponent<MetaPlayerBonuses>();
                if (root.GetComponent<PotionPouch>() == null) root.AddComponent<PotionPouch>();
            });
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            PatchPrefab(ServicesPath, root =>
            {
                var d = root.GetComponent<DialoguePanel>();
                if (d == null) d = root.AddComponent<DialoguePanel>();
                B.Set(d, "_font", font);
            });
            AssetDatabase.SaveAssets();
            log.AppendLine("PF_Player_Base: MetaPlayerBonuses + PotionPouch; PF_Core_Services: DialoguePanel");

            log.AppendLine(BuildScene());
            SetBuildScenes();
            log.AppendLine("Build Settings: Village (đầu) → Dungeon");
            return log.ToString();
        }

        // ================= Scene =================

        private static string BuildScene()
        {
            Scene src = EditorSceneManager.OpenScene(Root + "Scenes/Sandbox_Combat.unity", OpenSceneMode.Single);
            EditorSceneManager.SaveScene(src, VillageScene, true);
            Scene scene = EditorSceneManager.OpenScene(VillageScene, OpenSceneMode.Single);
            GameObject player = null;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "Environment" || go.name == "Dummies") Object.DestroyImmediate(go);
                else if (go.name == "Player")
                {
                    player = go;
                    go.transform.position = new Vector3(0f, 0.05f, -4f);
                }
                else if (go.TryGetComponent(out Light l) && l.type == LightType.Directional)
                {
                    l.color = new Color(1f, 0.86f, 0.68f);
                    l.intensity = 0.95f;
                    l.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                }
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.31f, 0.27f);

            Material grass = R.Lit("M_Village_Grass", Hex("#4E8A3A"));
            Material dirt = R.Lit("M_Village_Path", Hex("#8A6A45"));
            var world = new GameObject("Village").transform;

            // Mặt đất + đường đất + tường vô hình ở mép làng.
            R.Block(world, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(46f, 1f, 46f), grass);
            Path(world, dirt, new Vector3(0f, 0f, 5f), new Vector3(3f, 0.04f, 22f));
            Path(world, dirt, new Vector3(0f, 0f, 3.5f), new Vector3(21f, 0.04f, 3f));
            foreach ((Vector3 p, Vector3 s) in new[]
                     {
                         (new Vector3(0f, 1.5f, 19.5f), new Vector3(42f, 3f, 1f)), (new Vector3(0f, 1.5f, -19.5f), new Vector3(42f, 3f, 1f)),
                         (new Vector3(19.5f, 1.5f, 0f), new Vector3(1f, 3f, 42f)), (new Vector3(-19.5f, 1.5f, 0f), new Vector3(1f, 3f, 42f)),
                     })
            {
                GameObject wall = R.Block(world, "Bound", p, s, null);
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            }

            // Nhà mũ nấm (cửa hướng vào quảng trường).
            Model(world, "SM_V_House_Red", new Vector3(-12f, 0f, 4f), 90f, 1f, new Vector3(2.6f, 3f, 2.6f));
            Model(world, "SM_V_House_Brown", new Vector3(12f, 0f, 4f), -90f, 1f, new Vector3(2.3f, 3f, 2.3f));
            Model(world, "SM_V_House_Purple", new Vector3(-11f, 0f, -9f), 50f, 1f, new Vector3(2.4f, 3f, 2.4f));
            Model(world, "SM_V_House_Red", new Vector3(11.5f, 0f, -10f), -45f, 0.85f, new Vector3(2.6f, 3f, 2.6f));
            Model(world, "SM_V_House_Brown", new Vector3(-6f, 0f, 14f), 160f, 0.8f, new Vector3(2.3f, 3f, 2.3f));
            Model(world, "SM_V_House_Purple", new Vector3(7f, 0f, 14.5f), 200f, 0.75f, new Vector3(2.4f, 3f, 2.4f));

            // Tượng Cây Mẹ (chọn lớp) + cổng hầm ngục.
            GameObject statueGo = Model(world, "SM_V_MotherTreeStatue", new Vector3(0f, 0f, 8.5f), 180f, 1f, new Vector3(2.2f, 1f, 2.2f));
            var statue = statueGo.AddComponent<ClassStatue>();
            B.Set(statue, "_radius", 2.8f);
            GlowLight(statueGo.transform, new Vector3(0f, 2.2f, -0.5f), new Color(0.6f, 1f, 0.5f), 5f, 1.6f);
            GameObject gateGo = Model(world, "SM_V_DungeonGate", new Vector3(0f, 0f, 15.5f), 180f, 1.15f, null);
            var gate = gateGo.AddComponent<DungeonGate>();
            B.Set(gate, "_radius", 2.6f);
            B.Set(gate, "_statue", statue);
            GlowLight(gateGo.transform, new Vector3(0f, 1.6f, -0.6f), new Color(0.75f, 0.45f, 1f), 6f, 2.4f);
            foreach (float x in new[] { -1.4f, 1.4f })
                R.Block(gateGo.transform, "GatePost", new Vector3(x, 1.4f, 0f), new Vector3(0.6f, 2.8f, 0.6f), null).GetComponent<MeshRenderer>().enabled = false;

            // 4 NPC (đứng trước nhà, quay ra quảng trường).
            Npc(world, NpcRole.Elder, "Bà Già Rêu", "SM_V_Npc_Elder", new Vector3(-8.6f, 0f, 4f), 90f);
            Npc(world, NpcRole.Blacksmith, "Thợ Rèn Nấm Hương", "SM_V_Npc_Blacksmith", new Vector3(8.6f, 0f, 4f), -90f);
            Npc(world, NpcRole.Apothecary, "Cô Bán Thuốc Đom Đóm", "SM_V_Npc_Apothecary", new Vector3(-7.8f, 0f, -6.6f), 50f);
            Npc(world, NpcRole.Snail, "Chú Ốc Sên Ghi Chép", "SM_V_Npc_Snail", new Vector3(8f, 0f, -7f), -45f);

            // Đèn đom đóm dọc đường + quanh nhà.
            foreach (Vector3 p in new[]
                     {
                         new Vector3(-2.2f, 0f, -2f), new Vector3(2.2f, 0f, 1f), new Vector3(-2.2f, 0f, 6f), new Vector3(2.2f, 0f, 11f),
                         new Vector3(-9f, 0f, 7f), new Vector3(9f, 0f, 7f), new Vector3(-5f, 0f, -9f), new Vector3(5.5f, 0f, -9.5f),
                     })
            {
                GameObject lamp = Model(world, "SM_V_Lantern", p, Random(p) * 360f, 1.1f, null);
                GlowLight(lamp.transform, new Vector3(0.38f, 1.5f, 0f), new Color(1f, 0.78f, 0.4f), 6f, 1.8f);
            }

            ForestRing(world);
            Fireflies(world);
            Network.NetworkBuilder.PlaceStone(world); // T16: Đá Liên Lạc (co-op)

            var director = new GameObject("VillageDirector").AddComponent<VillageDirector>();
            if (player != null) B.Set(director, "_player", player.GetComponent<PlayerClass>());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "Scene " + VillageScene;
        }

        private static void Npc(Transform parent, NpcRole role, string name, string model, Vector3 pos, float yaw)
        {
            GameObject go = Model(parent, model, pos, yaw, 1.25f, null);
            go.name = "NPC_" + role;
            var body = go.AddComponent<CapsuleCollider>();
            body.radius = 0.45f;
            body.height = 1.8f;
            body.center = new Vector3(0f, 0.9f, 0f);
            var npc = go.AddComponent<VillageNpc>();
            B.Set(npc, "_role", (int)role);
            B.Set(npc, "_displayName", name);
            B.Set(npc, "_radius", 2.4f);
        }

        private static GameObject Model(Transform parent, string model, Vector3 pos, float yaw, float scale, Vector3? collider)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(EnvModels + model + ".fbx");
            if (asset == null) throw new System.Exception("Không thấy model " + model);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (collider.HasValue)
            {
                var box = go.AddComponent<BoxCollider>();
                box.size = collider.Value;
                box.center = Vector3.up * collider.Value.y * 0.5f;
            }
            return go;
        }

        private static void Path(Transform parent, Material mat, Vector3 center, Vector3 size)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.name = "Path";
            p.transform.SetParent(parent, false);
            p.transform.localPosition = center + Vector3.up * 0.02f;
            p.transform.localScale = size;
            p.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void GlowLight(Transform parent, Vector3 local, Color color, float range, float intensity)
        {
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = local;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        /// <summary>Rừng quanh làng (KayKit Forest, màu gốc của gói – tông Rừng Nấm).</summary>
        private static void ForestRing(Transform parent)
        {
            var decor = new GameObject("ForestRing").transform;
            decor.SetParent(parent, false);
            string[] trees = { "Tree_1_A_Color1", "Tree_2_A_Color1", "Tree_3_A_Color1", "Tree_4_A_Color1", "Bush_1_A_Color1", "Bush_2_A_Color1" };
            var rng = new System.Random(1414);
            for (int i = 0; i < 64; i++)
            {
                Vector3 p = R.PerimeterPoint(i / 64f, 18f + (float)rng.NextDouble() * 2.5f);
                if (Mathf.Abs(p.x) < 3f && p.z > 0f) continue; // chừa khoảng trống sau cổng
                string m = trees[rng.Next(trees.Length)];
                R.Model(decor, ForestDir + m + ".fbx", p, (float)rng.NextDouble() * 360f, 1.2f + (float)rng.NextDouble() * 0.7f);
            }
        }

        private static void Fireflies(Transform parent)
        {
            var go = new GameObject("Fireflies");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.4f, 1f), new Color(0.75f, 1f, 0.45f, 1f));
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 22f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 2.5f, 34f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Materials/M_FX_SporeParticle.mat");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ================= Tiện ích =================

        private static void SetBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == VillageScene || s.path == DungeonScene);
            scenes.Insert(0, new EditorBuildSettingsScene(DungeonScene, true));
            scenes.Insert(0, new EditorBuildSettingsScene(VillageScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void PatchPrefab(string path, System.Action<GameObject> patch)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                patch(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static float Random(Vector3 p) => Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f));

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
    }
}
