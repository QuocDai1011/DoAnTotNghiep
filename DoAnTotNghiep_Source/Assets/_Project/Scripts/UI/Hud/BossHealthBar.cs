using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies.Boss;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomHollow.UI.Hud
{
    /// <summary>
    /// Thanh máu boss ở giữa phía trên màn hình (GDD mục 10, HUD). Hiện khi <see cref="BossEngaged"/>, ẩn khi <see cref="BossDefeated"/>.
    /// Có vạch đánh dấu các ngưỡng chuyển phase của từng boss (Vua Slime 30%, Nhện Pha Lê 60% và 25%) và phần "máu vừa mất" giảm chậm phía sau.
    /// Dựng giao diện bằng code; nằm trên PF_Core_Services.
    /// </summary>
    public sealed class BossHealthBar : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private float _phaseMarker = 0.3f;
        private readonly System.Collections.Generic.List<RectTransform> _markers = new();
        private RectTransform _bg;

        private GameObject _root;
        private RectTransform _fill, _lag;
        private TextMeshProUGUI _name;
        private Health _boss;
        private float _lagValue = 1f;

        public bool IsVisible => _root != null && _root.activeSelf;
        public Health Boss => _boss;

        private void Awake()
        {
            Build();
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<BossEngaged>(OnEngaged);
            EventBus.Subscribe<BossDefeated>(OnDefeated);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<BossEngaged>(OnEngaged);
            EventBus.Unsubscribe<BossDefeated>(OnDefeated);
        }

        private void OnEngaged(BossEngaged e)
        {
            _boss = e.Health;
            _name.text = e.Name;
            SetMarkers(e.PhaseThresholds ?? new[] { _phaseMarker });
            _lagValue = 1f;
            _root.SetActive(true);
        }

        private void OnDefeated(BossDefeated e)
        {
            if (e.Health != _boss) return;
            _boss = null;
            _root.SetActive(false);
        }

        private void Update()
        {
            if (!IsVisible) return;
            if (_boss == null) { _root.SetActive(false); return; } // boss bị hủy (đổi tầng)
            float v = _boss.Normalized;
            _lagValue = Mathf.MoveTowards(_lagValue, v, Time.deltaTime * (_lagValue > v ? 0.35f : 5f));
            if (_lagValue < v) _lagValue = v;
            _fill.anchorMax = new Vector2(v, 1f);
            _lag.anchorMax = new Vector2(_lagValue, 1f);
        }

        private void Build()
        {
            _root = new GameObject("BossBar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _root.transform.SetParent(transform, false);
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform frame = Rect("Frame", _root.transform, new Color(0f, 0f, 0f, 0.7f));
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.93f);
            frame.sizeDelta = new Vector2(820f, 30f);

            RectTransform bg = Rect("Bg", frame, new Color(0.18f, 0.06f, 0.06f, 1f));
            Stretch(bg, 4f);
            _lag = Rect("Lag", bg, new Color(1f, 0.85f, 0.4f, 0.9f));
            Stretch(_lag, 0f);
            _fill = Rect("Fill", bg, new Color(0.85f, 0.2f, 0.18f, 1f));
            Stretch(_fill, 0f);

            _bg = bg;
            SetMarkers(new[] { _phaseMarker });

            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameGo.transform.SetParent(frame, false);
            _name = nameGo.GetComponent<TextMeshProUGUI>();
            if (_font != null) _name.font = _font;
            _name.fontSize = 30;
            _name.fontStyle = FontStyles.Bold;
            _name.alignment = TextAlignmentOptions.Center;
            _name.raycastTarget = false;
            var nr = _name.rectTransform;
            nr.anchorMin = new Vector2(0f, 1f);
            nr.anchorMax = new Vector2(1f, 1f);
            nr.pivot = new Vector2(0.5f, 0f);
            nr.sizeDelta = new Vector2(0f, 40f);
            nr.anchoredPosition = new Vector2(0f, 4f);
        }

        /// <summary>Vạch đánh dấu ngưỡng đổi phase (tạo thêm khi boss có nhiều phase hơn).</summary>
        private void SetMarkers(float[] thresholds)
        {
            while (_markers.Count < thresholds.Length)
            {
                RectTransform m = Rect("PhaseMarker", _bg, new Color(1f, 1f, 1f, 0.85f));
                m.sizeDelta = new Vector2(3f, 0f);
                _markers.Add(m);
            }
            for (int i = 0; i < _markers.Count; i++)
            {
                bool on = i < thresholds.Length;
                _markers[i].gameObject.SetActive(on);
                if (!on) continue;
                _markers[i].anchorMin = new Vector2(thresholds[i], 0f);
                _markers[i].anchorMax = new Vector2(thresholds[i], 1f);
            }
        }

        public int VisibleMarkerCount => _markers.FindAll(m => m.gameObject.activeSelf).Count;

        private static RectTransform Rect(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
