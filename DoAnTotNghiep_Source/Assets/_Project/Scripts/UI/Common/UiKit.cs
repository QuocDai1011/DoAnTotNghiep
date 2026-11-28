using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomHollow.UI.Common
{
    /// <summary>
    /// Hàm dựng uGUI bằng code dùng chung cho HUD, minimap, màn kết thúc (tham chiếu 1920 × 1080, scale theo màn hình).
    /// Dựng bằng code để không phụ thuộc prefab UI và dễ giải thích trong báo cáo.
    /// </summary>
    public static class UiKit
    {
        public static GameObject Canvas(string name, Transform parent, int sortingOrder, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            if (raycast) go.AddComponent<GraphicRaycaster>();
            return go;
        }

        public static RectTransform Rect(string name, Transform parent, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return (RectTransform)go.transform;
        }

        public static RectTransform Empty(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, TextAlignmentOptions align,
            FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.fontStyle = style;
            t.color = Color.white;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>Đặt neo + kích thước theo pixel tham chiếu.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        /// <summary>Thanh đầy theo chiều ngang: đặt <c>anchorMax.x</c> = giá trị 0..1.</summary>
        public static void SetFill(RectTransform fill, float value01) =>
            fill.anchorMax = new Vector2(Mathf.Clamp01(value01), fill.anchorMax.y);

        /// <summary>Thanh: nền + phần đầy (trả về phần đầy).</summary>
        public static RectTransform Bar(string name, Transform parent, Color back, Color fill, out RectTransform frame)
        {
            frame = Rect(name, parent, new Color(0f, 0f, 0f, 0.65f));
            RectTransform bg = Rect("Bg", frame, back).Stretch(3f);
            RectTransform f = Rect("Fill", bg, fill);
            f.anchorMin = Vector2.zero;
            f.anchorMax = Vector2.one;
            f.offsetMin = f.offsetMax = Vector2.zero;
            return f;
        }
    }
}
