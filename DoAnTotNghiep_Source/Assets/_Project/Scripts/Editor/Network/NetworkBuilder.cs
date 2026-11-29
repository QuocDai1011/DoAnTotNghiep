using System.IO;
using System.Text.RegularExpressions;
using Fusion;
using Fusion.Editor;
using Fusion.Photon.Realtime;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Network;
using MushroomHollow.UI.Hud;
using MushroomHollow.UI.Menu;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using B = MushroomHollow.Editor.Enemies.EnemyContentBuilder;

namespace MushroomHollow.Editor.Network
{
    /// <summary>
    /// Dựng nội dung T16 bằng code: App ID Photon (đọc từ docs/local/photon.txt, region "asia"), prefab LobbyPlayer,
    /// NetSession + bảng sảnh + ô nhập mã trên PF_Core_Services, Đá Liên Lạc giữa làng.
    /// T17: prefab người chơi mạng có thêm NetPlayer (avatar), prefab ảnh chụp phòng NetRoomState (Master Client object).
    /// </summary>
    public static class NetworkBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string ServicesPath = Root + "Resources/PF_Core_Services.prefab";
        private const string LobbyPrefabPath = Root + "Prefabs/Network/PF_Net_LobbyPlayer.prefab";
        private const string RoomStatePrefabPath = Root + "Prefabs/Network/PF_Net_RoomState.prefab";
        private const string PingPrefabPath = Root + "Prefabs/Network/PF_Net_PingMarker.prefab";
        private const string GhostMaterialPath = Root + "Art/Materials/M_Net_Ghost.mat";
        private const string RingMaterialPath = Root + "Art/Materials/M_Net_TeamRing.mat";
        private const string PlayerPrefab = Root + "Prefabs/Player/PF_Player_Base.prefab";
        private const string DatabasePath = Root + "Resources/GameDatabase.asset";
        private const string StoneModel = Root + "Art/Models/Environment/SM_V_CommStone.fbx";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string VillageScene = Root + "Scenes/Village.unity";
        public const string FixedRegion = "asia";

        /// <summary>File chứa App ID (đã gitignore). Đường dẫn tính từ thư mục project Unity.</summary>
        public static string AppIdFile => Path.GetFullPath(Path.Combine(Application.dataPath, "../../docs/local/photon.txt"));

        [MenuItem("Mushroom Hollow/Network/Build T16 (Fusion + Lobby + Comm Stone)")]
        public static void BuildMenu() => Debug.Log("[NetworkBuilder]\n" + Build());

        [MenuItem("Mushroom Hollow/Network/Build T17 (NetPlayer + Room State)")]
        public static void BuildT17Menu() => Debug.Log("[NetworkBuilder]\n" + BuildNetworkObjects());

        [MenuItem("Mushroom Hollow/Network/Build T18 (Co-op Rules + Team HUD)")]
        public static void BuildT18Menu() => Debug.Log("[NetworkBuilder]\n" + BuildCoopRules());

        [MenuItem("Mushroom Hollow/Network/Apply Photon App ID")]
        public static void ApplyAppIdMenu() => Debug.Log("[NetworkBuilder] " + ApplyAppId());

        public static string Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty) return "Scene hiện tại có thay đổi chưa lưu, hãy lưu hoặc bỏ trước.";
            var log = new System.Text.StringBuilder();
            log.AppendLine(ApplyAppId());

            log.Append(BuildNetworkObjects());

            Art.PaletteBuilder.Build(); // gán vật liệu bảng màu cho SM_V_CommStone mới xuất
            Scene scene = EditorSceneManager.OpenScene(VillageScene, OpenSceneMode.Single);
            Transform world = null;
            foreach (GameObject go in scene.GetRootGameObjects()) if (go.name == "Village") world = go.transform;
            if (world == null) return log.AppendLine("Không thấy object Village trong scene – chạy Village builder trước.").ToString();
            PlaceStone(world);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("Village: Đá Liên Lạc ở giữa làng");
            return log.ToString();
        }

        // ---------- Photon App ID ----------

        /// <summary>
        /// Ghi App ID Fusion + region cố định vào PhotonAppSettings. App ID không bao giờ in ra log; file asset đã gitignore.
        /// </summary>
        public static string ApplyAppId()
        {
            if (!File.Exists(AppIdFile)) return "Không thấy docs/local/photon.txt – co-op sẽ không kết nối được.";
            Match m = Regex.Match(File.ReadAllText(AppIdFile), "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            if (!m.Success) return "docs/local/photon.txt không chứa App ID hợp lệ.";
            FusionGlobalScriptableObjectUtils.EnsureAssetExists<PhotonAppSettings>();
            PhotonAppSettings settings = PhotonAppSettings.Global;
            bool changed = settings.AppSettings.AppIdFusion != m.Value || settings.AppSettings.FixedRegion != FixedRegion;
            if (changed)
            {
                settings.AppSettings.AppIdFusion = m.Value;
                settings.AppSettings.FixedRegion = FixedRegion;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            return $"PhotonAppSettings: App ID đã gán ({(changed ? "cập nhật" : "không đổi")}), region cố định \"{FixedRegion}\".";
        }

        /// <summary>Trước khi build: bảo đảm bản build có App ID (máy mới clone repo chưa có PhotonAppSettings.asset).</summary>
        private sealed class EnsureAppIdBeforeBuild : IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;
            public void OnPreprocessBuild(BuildReport report) => Debug.Log("[NetworkBuilder] " + ApplyAppId());
        }

        // ---------- Prefab mạng + PF_Core_Services ----------

        /// <summary>Prefab người chơi mạng (LobbyPlayer + NetPlayer), ảnh chụp phòng, gắn NetSession / bảng sảnh / ô nhập mã vào PF_Core_Services.</summary>
        public static string BuildNetworkObjects()
        {
            var log = new System.Text.StringBuilder();
            NetworkObject lobby = BuildNetworkPrefab(LobbyPrefabPath, typeof(LobbyPlayer), typeof(NetPlayer));
            NetworkObject roomState = BuildNetworkPrefab(RoomStatePrefabPath, typeof(NetRoomState));
            NetworkProjectConfigUtilities.RebuildPrefabTable(); // nạp lại NetworkProjectConfig để prefab có prefab id khi Spawn
            lobby = AssetDatabase.LoadAssetAtPath<NetworkObject>(LobbyPrefabPath);
            roomState = AssetDatabase.LoadAssetAtPath<NetworkObject>(RoomStatePrefabPath);
            log.AppendLine($"Prefab {LobbyPrefabPath} (LobbyPlayer + NetPlayer), {RoomStatePrefabPath} (NetRoomState)");

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            PatchPrefab(ServicesPath, root =>
            {
                var s = root.GetComponent<NetSession>() ?? root.AddComponent<NetSession>();
                B.Set(s, "_lobbyPlayerPrefab", lobby);
                B.Set(s, "_roomStatePrefab", roomState);
                var l = root.GetComponent<LobbyPanel>() ?? root.AddComponent<LobbyPanel>();
                B.Set(l, "_font", font);
                var c = root.GetComponent<RoomCodePanel>() ?? root.AddComponent<RoomCodePanel>();
                B.Set(c, "_font", font);
            });
            AssetDatabase.SaveAssets();
            log.AppendLine("PF_Core_Services: NetSession (+ prefab ảnh chụp phòng) + LobbyPanel + RoomCodePanel");
            return log.ToString();
        }

        // ---------- T18: luật co-op ----------

        /// <summary>
        /// Vật liệu hồn ma + vòng màu đồng đội, prefab dấu ping, danh sách prefab đạn người chơi (dựng lại hình ảnh ở máy khác),
        /// CoopLife + GhostLook trên PF_Player_Base, TeamHud trên PF_Core_Services.
        /// </summary>
        public static string BuildCoopRules()
        {
            var log = new System.Text.StringBuilder();
            Material ghost = UnlitMaterial(GhostMaterialPath, new Color(0.55f, 0.85f, 1f, 0.35f), transparent: true);
            Material ring = UnlitMaterial(RingMaterialPath, Color.white, transparent: false);
            log.AppendLine($"Vật liệu {GhostMaterialPath}, {RingMaterialPath}");

            GameObject ping = BuildPingPrefab(ring);
            log.AppendLine("Prefab " + PingPrefabPath);

            var projectiles = new System.Collections.Generic.List<GameObject>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go != null && go.GetComponent<Projectile>() != null) projectiles.Add(go);
            }
            projectiles.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            db.EditorSetupCoop(projectiles.ToArray(), ghost, ring, ping);
            EditorUtility.SetDirty(db);
            log.AppendLine($"GameDatabase: {projectiles.Count} prefab đạn người chơi ({string.Join(", ", projectiles.ConvertAll(x => x.name))})");

            PatchPrefab(PlayerPrefab, root =>
            {
                if (root.GetComponent<GhostLook>() == null) root.AddComponent<GhostLook>();
                if (root.GetComponent<CoopLife>() == null) root.AddComponent<CoopLife>();
            });
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            PatchPrefab(ServicesPath, root =>
            {
                var t = root.GetComponent<TeamHud>() ?? root.AddComponent<TeamHud>();
                B.Set(t, "_font", font);
            });
            AssetDatabase.SaveAssets();
            log.AppendLine("PF_Player_Base: CoopLife + GhostLook; PF_Core_Services: TeamHud");
            return log.ToString();
        }

        private static Material UnlitMaterial(string path, Color color, bool transparent)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildPingPrefab(Material ring)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PingPrefabPath)!);
            var root = new GameObject("PF_Net_PingMarker");
            try
            {
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "Ring";
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(root.transform, false);
                disc.transform.localScale = new Vector3(1.4f, 0.01f, 1.4f);
                disc.GetComponent<MeshRenderer>().sharedMaterial = ring;
                GameObject pin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pin.name = "Pin";
                Object.DestroyImmediate(pin.GetComponent<Collider>());
                pin.transform.SetParent(root.transform, false);
                pin.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                pin.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
                pin.GetComponent<MeshRenderer>().sharedMaterial = ring;
                foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var marker = root.AddComponent<PingMarker>();
                B.Set(marker, "_bob", pin.transform);
                PrefabUtility.SaveAsPrefabAsset(root, PingPrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(PingPrefabPath);
        }

        private static NetworkObject BuildNetworkPrefab(string path, params System.Type[] behaviours)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var go = new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                go.AddComponent<NetworkObject>();
                foreach (System.Type t in behaviours) go.AddComponent(t);
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
        }

        // ---------- Đá Liên Lạc ----------

        /// <summary>Đặt (hoặc đặt lại) Đá Liên Lạc ở góc ngã tư giữa làng, quay về phía chỗ người chơi xuất hiện. Village builder cũng gọi.</summary>
        public static void PlaceStone(Transform world)
        {
            Transform old = world.Find("CommStone");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(StoneModel);
            if (asset == null) throw new FileNotFoundException("Chưa có model – chạy art/tools/mh_palette.py trong Blender trước.", StoneModel);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = "CommStone";
            go.transform.SetParent(world, false);
            go.transform.localPosition = new Vector3(4.6f, 0f, -0.6f);
            go.transform.localRotation = Quaternion.Euler(0f, -132f, 0f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(1.4f, 2.6f, 0.9f);
            box.center = new Vector3(0f, 1.3f, 0f);
            var stone = go.AddComponent<CommStone>();
            B.Set(stone, "_radius", 2.4f);
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.8f, 0.8f);
            l.type = LightType.Point;
            l.color = new Color(0.45f, 0.85f, 1f);
            l.range = 5f;
            l.intensity = 2f;
            l.shadows = LightShadows.None;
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
    }
}
