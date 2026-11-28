using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T11 – mọi model tự dựng / đã chuyển palette chỉ dùng 1 material chung, UV nằm đúng tâm ô màu.</summary>
    public sealed class PaletteTests
    {
        private const string TexturePath = "Assets/_Project/Art/Textures/T_MH_Palette.png";
        private const string MaterialPath = "Assets/_Project/Art/Materials/M_MH_Palette.mat";
        private static readonly string[] Folders = { "Assets/_Project/Art/Models/Enemies", "Assets/_Project/Art/Models/Environment" };
        private const int Grid = 16;

        private static string[] ModelPaths() =>
            AssetDatabase.FindAssets("t:Model", Folders).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();

        [Test]
        public void PaletteTexture_Is256Point_NoMipmap()
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            Assert.IsNotNull(ti, "Thiếu T_MH_Palette.png");
            Assert.AreEqual(FilterMode.Point, ti.filterMode);
            Assert.IsFalse(ti.mipmapEnabled);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            Assert.AreEqual(256, tex.width);
            Assert.AreEqual(256, tex.height);
        }

        [Test]
        public void AllPaletteModels_UseOnlyPaletteMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(mat, "Thiếu M_MH_Palette.mat");
            string[] paths = ModelPaths();
            Assert.GreaterOrEqual(paths.Length, 18);
            foreach (string p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        Assert.AreSame(mat, m, p + " dùng material khác: " + (m ? m.name : "null"));
            }
        }

        [Test]
        public void AllPaletteModels_UvsSitAtCellCentres()
        {
            foreach (string p in ModelPaths())
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var uvs = mf.sharedMesh.uv;
                    Assert.IsNotEmpty(uvs, p + " không có UV");
                    foreach (var uv in uvs)
                    {
                        float fx = uv.x * Grid - 0.5f, fy = uv.y * Grid - 0.5f;
                        Assert.That(Mathf.Abs(fx - Mathf.Round(fx)), Is.LessThan(0.01f), p + " UV lệch ô: " + uv);
                        Assert.That(Mathf.Abs(fy - Mathf.Round(fy)), Is.LessThan(0.01f), p + " UV lệch ô: " + uv);
                    }
                }
            }
        }
    }
}
