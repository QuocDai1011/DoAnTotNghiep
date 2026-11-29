using System.Text;
using MushroomHollow.Core;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Network;
using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomHollow.UI.Menu
{
    /// <summary>
    /// Bảng sảnh co-op góc trên phải (T16): mã phòng, danh sách người chơi (lớp đã chọn, Sẵn sàng, chủ phòng), phím R bật/tắt Sẵn sàng.
    /// Chỉ hiện ở làng khi đang trong phòng; dòng trạng thái (đang kết nối / lỗi) hiện vài giây. Dựng bằng code, nằm trên PF_Core_Services.
    /// </summary>
    public sealed class LobbyPanel : MonoBehaviour
    {
        private const float MessageSeconds = 5f;

        [SerializeField] private TMP_FontAsset _font;

        private GameObject _root;
        private RectTransform _box;
        private TextMeshProUGUI _title, _list, _hint, _message;
        private string _lastMessage;
        private float _messageUntil;
        private readonly StringBuilder _sb = new();

        public bool IsShown => _box != null && _box.gameObject.activeSelf;
        public string ListText => _list != null ? _list.text : string.Empty;

        private void Awake() => Build();

        private void Update()
        {
            NetSession s = NetSession.Instance;
            GameManager gm = GameManager.Instance;
            bool inHub = gm == null || gm.State == GameState.Hub;

            if (s != null && s.Message != _lastMessage)
            {
                _lastMessage = s.Message;
                _messageUntil = Time.unscaledTime + (s.Status == NetStatus.Connecting ? 60f : MessageSeconds);
            }
            bool showMsg = s != null && inHub && !string.IsNullOrEmpty(s.Message) && Time.unscaledTime < _messageUntil;
            _message.gameObject.SetActive(showMsg);
            if (showMsg)
            {
                _message.text = s.Message;
                _message.color = s.Status == NetStatus.Failed ? new Color(1f, 0.55f, 0.45f) : new Color(0.7f, 0.92f, 1f);
            }

            bool show = s != null && s.IsShared && inHub;
            _box.gameObject.SetActive(show);
            if (!show) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame && !InputGate.GameplayBlocked) s.ToggleReady();
            Refresh(s);
        }

        private void Refresh(NetSession s)
        {
            int ready = s.ReadyCount(out int total);
            _title.text = $"Phòng <b>{s.Code}</b>   {total}/{NetSession.MaxPlayers} người";
            _sb.Clear();
            foreach (LobbyPlayer p in LobbyPlayer.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                string cls = ClassName(p.ClassId.ToString());
                _sb.Append(p.Ready ? "<color=#8CF08C>[Sẵn sàng]</color> " : "<color=#888888>[Chờ]</color> "); // font LiberationSans không có ✔ ○ ★
                _sb.Append("Người chơi ").Append(p.Owner.PlayerId);
                if (p.IsLocal) _sb.Append(" (bạn)");
                if (p.IsMaster) _sb.Append(" <color=#FFD36B>(chủ phòng)</color>");
                _sb.Append("\n    <size=80%><color=#BBBBBB>").Append(cls).Append("</color></size>\n");
            }
            _list.text = _sb.ToString().TrimEnd();
            LobbyPlayer me = s.Local;
            string mine = me != null && me.Ready ? "R: hủy Sẵn sàng" : "R: Sẵn sàng";
            _hint.text = s.IsMaster
                ? $"{mine} · {ready}/{total} sẵn sàng · đủ thì vào cổng dẫn cả nhóm"
                : $"{mine} · {ready}/{total} sẵn sàng · chờ chủ phòng mở cổng";
        }

        private static string ClassName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Chưa chọn lớp (Tượng Cây Mẹ)";
            ClassDefinition c = GameDatabase.Instance != null ? GameDatabase.Instance.Find<ClassDefinition>(id) : null;
            return c != null ? c.DisplayName : id;
        }

        private void Build()
        {
            _root = UiKit.Canvas("Lobby", transform, 12, raycast: false);
            _box = UiKit.Rect("Box", _root.transform, new Color(0.06f, 0.09f, 0.12f, 0.85f))
                .Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -120f), new Vector2(440f, 330f));
            _title = UiKit.Text("Title", _box, _font, 26, TextAlignmentOptions.TopLeft);
            _title.color = new Color(0.55f, 0.88f, 1f);
            _title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(410f, 36f));
            _list = UiKit.Text("List", _box, _font, 24, TextAlignmentOptions.TopLeft);
            _list.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -56f), new Vector2(410f, 220f));
            _hint = UiKit.Text("Hint", _box, _font, 18, TextAlignmentOptions.BottomLeft);
            _hint.textWrappingMode = TextWrappingModes.Normal;
            _hint.color = new Color(1f, 1f, 1f, 0.6f);
            _hint.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 10f), new Vector2(410f, 48f));
            _box.gameObject.SetActive(false);

            _message = UiKit.Text("Message", _root.transform, _font, 26, TextAlignmentOptions.Center);
            _message.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1200f, 40f));
            _message.gameObject.SetActive(false);
        }
    }
}
