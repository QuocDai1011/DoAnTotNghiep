using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Editor.Art
{
    /// <summary>
    /// T11 – bảng màu chung. Script Blender <c>art/tools/mh_palette.py</c> đã đặt UV của mọi mặt vào một ô màu
    /// trên <c>T_MH_Palette.png</c> (16 × 16 ô) và đặt tên material trong FBX là "MH_Palette".
    /// Builder này: chỉnh texture (Point, không mipmap, không nén), tạo material <c>M_MH_Palette</c> (URP Lit)
    /// rồi remap material "MH_Palette" của mọi FBX trong Enemies/ và Environment/ sang material đó.
    /// </summary>
    public static class PaletteBuilder
    {
        public const string TexturePath = "Assets/_Project/Art/Textures/T_MH_Palette.png";
        public const string MaterialPath = "Assets/_Project/Art/Materials/M_MH_Palette.mat";
        public const string PaletteMaterialName = "MH_Palette";
        public static readonly string[] ModelFolders = { "Assets/_Project/Art/Models/Enemies", "Assets/_Project/Art/Models/Environment" };

        [MenuItem("Mushroom Hollow/Art/Apply Palette Material")]
        public static void Build()
        {
            Texture2D tex = SetupTexture();
            Material mat = SetupMaterial(tex);
            int n = RemapModels(mat);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Palette] M_MH_Palette gán cho {n} model.");
        }

        private static Texture2D SetupTexture()
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            if (ti == null) throw new System.IO.FileNotFoundException("Chưa có bảng màu – chạy art/tools/mh_palette.py trong Blender trước.", TexturePath);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = false;          // mỗi mặt chỉ đọc 1 điểm giữa ô; mipmap sẽ trộn các ô cạnh nhau
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }

        private static Material SetupMaterial(Texture2D tex)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.15f);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Remap material "MH_Palette" của mọi FBX trong <see cref="ModelFolders"/>. Trả về số model đã gán.</summary>
        private static int RemapModels(Material mat)
        {
            int count = 0;
            foreach (string path in PaletteModelPaths())
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), PaletteMaterialName);
                mi.RemoveRemap(id);
                mi.AddRemap(id, mat);
                mi.SaveAndReimport();
                count++;
            }
            return count;
        }

        public static IEnumerable<string> PaletteModelPaths()
        {
            return AssetDatabase.FindAssets("t:Model", ModelFolders)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                .Distinct();
        }
    }
}
