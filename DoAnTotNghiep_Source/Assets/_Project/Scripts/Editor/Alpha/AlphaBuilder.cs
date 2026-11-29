using System.Collections.Generic;
using MushroomHollow.Data;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.UI.Menu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using B = MushroomHollow.Editor.Enemies.EnemyContentBuilder;
using R = MushroomHollow.Editor.Dungeon.RoomTemplateBuilder;

namespace MushroomHollow.Editor.Alpha
{
    /// <summary>
    /// Dựng nội dung T15 (Alpha, mốc M3) bằng code: đủ 30 vật phẩm (12 có sẵn + 18 mở khóa), tinh anh ở phòng thường Tầng 2–3 (10%),
    /// vòng báo trước dùng chung trong GameDatabase, scene MainMenu (chọn 3 khe lưu) đứng đầu Build Settings.
    /// </summary>
    public static class AlphaBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string EnvModels = Root + "Art/Models/Environment/";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        public const string MainMenuScene = Root + "Scenes/MainMenu.unity";
        public const string VillageScene = Root + "Scenes/Village.unity";
        public const string DungeonScene = Root + "Scenes/Dungeon.unity";

        [MenuItem("Mushroom Hollow/Alpha/Build T15 (30 Items + Elites + MainMenu)")]
        public static void BuildMenu() => Debug.Log("[AlphaBuilder]\n" + Build());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            var log = new System.Text.StringBuilder();
            log.AppendLine(Items.ItemContentBuilder.RebuildItemsOnly());

            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(Root + "Resources/GameDatabase.asset");
            B.Set(db, "_telegraphCircle", AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/FX/PF_FX_Telegraph_Circle.prefab"));
            EditorUtility.SetDirty(db);

            foreach (string f in new[] { "FLR_Floor2", "FLR_Floor3" })
            {
                var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(Root + "Data/Floors/" + f + ".asset");
                if (cfg == null) continue;
                B.Set(cfg, "_eliteRoomChance", 0.1f);
                EditorUtility.SetDirty(cfg);
            }
            AssetDatabase.SaveAssets();
            log.AppendLine("Tinh anh: phòng Tinh anh mỗi đợt 1 con; phòng thường Tầng 2–3: 10%");

            log.AppendLine(BuildMainMenu());
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == MainMenuScene || s.path == VillageScene || s.path == DungeonScene);
            scenes.InsertRange(0, new[]
            {
                new EditorBuildSettingsScene(MainMenuScene, true), new EditorBuildSettingsScene(VillageScene, true), new EditorBuildSettingsScene(DungeonScene, true),
            });
            EditorBuildSettings.scenes = scenes.ToArray();
            log.AppendLine("Build Settings: MainMenu → Village → Dungeon");
            return log.ToString();
        }

        private static string BuildMainMenu()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            R.LoadMaterials();
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.TryGetComponent(out Camera cam))
                {
                    go.transform.SetPositionAndRotation(new Vector3(0f, 4.5f, -11f), Quaternion.Euler(14f, 0f, 0f));
                    cam.fieldOfView = 45f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.08f, 0.1f, 0.14f);
                }
                if (go.TryGetComponent(out Light l) && l.type == LightType.Directional)
                {
                    l.color = new Color(0.75f, 0.7f, 1f);
                    l.intensity = 0.5f;
                    l.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
                }
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.3f);

            // Phông nền: làng ban đêm (GDD mục 10: nền là làng ban đêm).
            var set = new GameObject("Backdrop").transform;
            R.Block(set, "Ground", new Vector3(0f, -0.5f, 4f), new Vector3(40f, 1f, 30f), R.Lit("M_Village_Grass", new Color(0.31f, 0.54f, 0.23f)));
            Prop(set, "SM_V_MotherTreeStatue", new Vector3(0f, 0f, 6f), 180f, 1.3f);
            Prop(set, "SM_V_House_Red", new Vector3(-7.5f, 0f, 7f), 150f, 1f);
            Prop(set, "SM_V_House_Purple", new Vector3(7.5f, 0f, 8f), 210f, 1f);
            Prop(set, "SM_V_House_Brown", new Vector3(-12f, 0f, 13f), 160f, 1f);
            Prop(set, "SM_V_Npc_Elder", new Vector3(-2.2f, 0f, 2.5f), 200f, 1.3f);
            Prop(set, "SM_V_Npc_Snail", new Vector3(2.6f, 0f, 2.2f), 160f, 1.3f);
            foreach (Vector3 p in new[] { new Vector3(-4f, 0f, 3f), new Vector3(4.5f, 0f, 4f), new Vector3(0f, 0f, 9f) })
            {
                GameObject lamp = Prop(set, "SM_V_Lantern", p, 0f, 1.2f);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(lamp.transform, false);
                glow.transform.localPosition = new Vector3(0.38f, 1.5f, 0f);
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.78f, 0.4f);
                glow.range = 7f;
                glow.intensity = 2.5f;
            }
            var statueGlow = new GameObject("StatueGlow").AddComponent<Light>();
            statueGlow.transform.SetParent(set, false);
            statueGlow.transform.localPosition = new Vector3(0f, 3f, 5f);
            statueGlow.type = LightType.Point;
            statueGlow.color = new Color(0.6f, 1f, 0.5f);
            statueGlow.range = 8f;
            statueGlow.intensity = 3f;

            new GameObject("MainMenu").AddComponent<MainMenuController>();
            var title = new GameObject("TitleScreen").AddComponent<TitleScreen>();
            B.Set(title, "_font", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath));

            EditorSceneManager.SaveScene(scene, MainMenuScene);
            return "Scene " + MainMenuScene;
        }

        private static GameObject Prop(Transform parent, string model, Vector3 pos, float yaw, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(EnvModels + model + ".fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }
    }
}
