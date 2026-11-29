using System.Collections.Generic;
using System.Text;
using MushroomHollow.Core;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Network;
using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomHollow.UI.Hud
{
    /// <summary>
    /// Giao diện đồng đội khi chơi co-op (Lộ trình T18): tên + trạng thái trên đầu mỗi đồng đội (màu riêng),
    /// mũi tên ở mép màn hình chỉ hướng đồng đội đang khuất, danh sách đội (lớp, máu, Gục/Hồn ma) bên trái,
    /// và ping bằng chuột giữa. Chỉ hiện khi đang trong phòng co-op. Dựng bằng code, nằm trên PF_Core_Services.
    /// </summary>
    public sealed class TeamHud : MonoBehaviour
    {
        private const float EdgeMargin = 48f;

        [SerializeField] private TMP_FontAsset _font;

        private sealed class Marker
        {
            public RectTransform Root;
            public TextMeshProUGUI Label;
            public RectTransform Arrow;
            public UnityEngine.UI.Image ArrowImage;
        }

        private GameObject _root;
        private RectTransform _canvasRect;
        private TextMeshProUGUI _list;
        private readonly Dictionary<int, Marker> _markers = new();
        private readonly List<int> _seen = new();
        private readonly StringBuilder _sb = new();

        private void Awake()
        {
            _root = UiKit.Canvas("Team", transform, 11, raycast: false);
            _canvasRect = (RectTransform)_root.transform;
            _list = UiKit.Text("TeamList", _root.transform, _font, 22, TextAlignmentOptions.TopLeft);
            _list.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 60f), new Vector2(420f, 200f));
            _root.SetActive(false);
        }

        private void LateUpdate()
        {
            NetSession s = NetSession.Instance;
            bool show = s != null && s.IsShared && CombatRegistry.LocalPlayer != null;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            HandlePing(s);
            Camera cam = Camera.main;
            _seen.Clear();
            _sb.Clear();
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                string state = p.LifeState switch { LifeState.Downed => " <color=#FF7A6B>[Gục]</color>", LifeState.Ghost => " <color=#9AD8FF>[Hồn ma]</color>", _ => "" };
                string hex = ColorUtility.ToHtmlStringRGB(p.Color);
                _sb.Append("<color=#").Append(hex).Append(">P").Append(p.PlayerId).Append("</color> ")
                   .Append(ClassName(p.ClassId)).Append(p.IsLocal ? " (bạn)" : "")
                   .Append("  <size=85%>").Append(p.Hp).Append('/').Append(p.MaxHp).Append("</size>").Append(state).Append('\n');
                if (p.IsLocal || p.Proxy == null || cam == null) continue;
                _seen.Add(p.PlayerId);
                UpdateMarker(p, cam, state);
            }
            _list.text = _sb.ToString().TrimEnd();
            HideUnseen();
        }

        private void UpdateMarker(NetPlayer p, Camera cam, string state)
        {
            if (!_markers.TryGetValue(p.PlayerId, out Marker m)) _markers[p.PlayerId] = m = CreateMarker();
            m.Root.gameObject.SetActive(true);
            Vector3 world = p.Proxy.transform.position + Vector3.up * 2.3f;
            Vector3 sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            if (behind) sp = -sp;
            bool onScreen = !behind && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
            m.Label.text = $"P{p.PlayerId}{state}";
            m.Label.color = p.Color;
            m.ArrowImage.color = p.Color;
            m.Arrow.gameObject.SetActive(!onScreen);

            Vector2 centre = new(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 pos = new(sp.x, sp.y);
            if (!onScreen)
            {
                // Kẹp vào mép màn hình theo hướng từ tâm tới đồng đội; mũi tên quay về phía đó.
                Vector2 dir = (pos - centre).normalized;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
                float sx = (Screen.width * 0.5f - EdgeMargin) / Mathf.Max(0.0001f, Mathf.Abs(dir.x));
                float sy = (Screen.height * 0.5f - EdgeMargin) / Mathf.Max(0.0001f, Mathf.Abs(dir.y));
                pos = centre + dir * Mathf.Min(sx, sy);
                m.Arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 45f);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, pos, null, out Vector2 local);
            m.Root.anchoredPosition = local;
        }

        private Marker CreateMarker()
        {
            RectTransform root = UiKit.Empty("Mate", _root.transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(200f, 40f);
            RectTransform arrow = UiKit.Rect("Arrow", root, Color.white);
            arrow.sizeDelta = new Vector2(22f, 22f);
            arrow.anchoredPosition = Vector2.zero;
            TextMeshProUGUI label = UiKit.Text("Name", root, _font, 22, TextAlignmentOptions.Center, FontStyles.Bold);
            label.rectTransform.sizeDelta = new Vector2(200f, 30f);
            label.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            return new Marker { Root = root, Label = label, Arrow = arrow, ArrowImage = arrow.GetComponent<UnityEngine.UI.Image>() };
        }

        private void HideUnseen()
        {
            foreach (var kv in _markers)
                if (!_seen.Contains(kv.Key) && kv.Value.Root.gameObject.activeSelf) kv.Value.Root.gameObject.SetActive(false);
        }

        /// <summary>
        /// Nút Ping (chuột giữa / LB): ping điểm đang ngắm trên mặt sàn (mọi người cùng tầng thấy dấu màu của mình).
        /// Tay cầm: điểm cách nhân vật 5 m theo hướng ngắm.
        /// </summary>
        private static void HandlePing(NetSession s)
        {
            Health me = CombatRegistry.LocalPlayer;
            if (me == null || InputGate.GameplayBlocked || !me.TryGetComponent(out PlayerController pc)) return;
            PlayerInputData input = pc.CurrentInput;
            if (!input.IsPressed(PlayerButtons.Ping)) return;
            Vector3 point = input.IsStickAim || input.AimPoint == Vector3.zero
                ? me.transform.position + input.AimWorld.normalized * 5f
                : input.AimPoint;
            NetPlayer mine = null;
            foreach (NetPlayer p in NetPlayer.All) if (p != null && p.IsLocal) { mine = p; break; }
            if (mine != null) mine.Ping(point);
        }

        private static string ClassName(string id)
        {
            ClassDefinition c = string.IsNullOrEmpty(id) || GameDatabase.Instance == null ? null : GameDatabase.Instance.Find<ClassDefinition>(id);
            return c != null ? c.DisplayName : "?";
        }
    }
}
