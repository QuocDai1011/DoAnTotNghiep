using System.IO;
using System.Text.RegularExpressions;
using Fusion;
using Fusion.Editor;
using Fusion.Photon.Realtime;
using MushroomHollow.Network;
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
