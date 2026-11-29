using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;

namespace MushroomHollow.UI.Menu
{
    /// <summary>Chữ tiêu đề của MainMenu (tên game, phiên bản). Dựng bằng code; bảng chọn khe là bảng lựa chọn chung.</summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset _font;

        private void Awake()
        {
            GameObject root = UiKit.Canvas("Title", transform, 5, raycast: false);
            TextMeshProUGUI title = UiKit.Text("Name", root.transform, _font, 96, TextAlignmentOptions.Center, FontStyles.Bold);
            title.text = "MUSHROOM HOLLOW";
            title.color = new Color(0.95f, 0.85f, 0.55f);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1600f, 120f));
            TextMeshProUGUI sub = UiKit.Text("Sub", root.transform, _font, 28, TextAlignmentOptions.Center);
            sub.text = "Hầm Ngục Nấm · Tộc Nấm Tí Hon chống lại Nấm Mốc Đen";
            sub.color = new Color(1f, 1f, 1f, 0.75f);
            sub.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1600f, 40f)); // dưới cùng, không đè tiêu đề bảng chọn khe
            TextMeshProUGUI ver = UiKit.Text("Version", root.transform, _font, 20, TextAlignmentOptions.BottomRight);
            ver.text = "v" + Application.version;
            ver.color = new Color(1f, 1f, 1f, 0.5f);
            ver.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 14f), new Vector2(300f, 30f));
        }
    }
}
