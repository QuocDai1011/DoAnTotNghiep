using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Rewards;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MushroomHollow.UI.Rewards
{
    /// <summary>
    /// Bảng lựa chọn dùng chung (GDD mục 10): các thẻ nằm ngang, mỗi thẻ có tên, nhãn (độ hiếm/giá, màu viền), mô tả.
    /// Phục vụ: quả cầu thưởng (<see cref="RewardOpened"/>), cửa hàng, suối, chọn lớp (<see cref="ChoiceRequested"/>).
    /// Chọn bằng chuột hoặc tay cầm (thẻ đầu được chọn sẵn); Esc / nút B đóng (nếu cho phép).
    /// Không dừng game (co-op không dừng được); trong lúc mở thì chặn input gameplay qua <see cref="InputGate"/>.
    /// Giao diện dựng bằng code lúc khởi động; nằm trên PF_Core_Services.
    /// </summary>
    public sealed class RewardChoicePanel : MonoBehaviour
    {
        public const int MaxCards = 6;

        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Vector2 _cardSize = new(360f, 440f);

        private readonly List<Card> _cards = new(MaxCards);
        private GameObject _root;
        private TextMeshProUGUI _title, _hint;
        private object _owner;
        private Action<int> _onChosen;
        private Action _onCancel;
        private bool _cancellable, _keepOpen;
        private bool _gateHeld;

        private sealed class Card
        {
            public Button Button;
            public Image Border;
            public TextMeshProUGUI Name, Tag, Body;
        }

        public bool IsOpen => _root != null && _root.activeSelf;
        public int CardCount { get; private set; }
        public object Owner => _owner;

        private void Awake()
        {
            BuildUi();
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<RewardOpened>(OnRewardOpened);
            EventBus.Subscribe<RewardClosed>(OnRewardClosed);
            EventBus.Subscribe<ChoiceRequested>(OnChoiceRequested);
            EventBus.Subscribe<ChoiceClosed>(OnChoiceClosed);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<RewardOpened>(OnRewardOpened);
            EventBus.Unsubscribe<RewardClosed>(OnRewardClosed);
            EventBus.Unsubscribe<ChoiceRequested>(OnChoiceRequested);
            EventBus.Unsubscribe<ChoiceClosed>(OnChoiceClosed);
            ReleaseGate();
        }

        // ---------- Quả cầu thưởng ----------
        private void OnRewardOpened(RewardOpened e)
        {
            RewardOrb orb = e.Orb;
            GameObject player = e.Player;
            IReadOnlyList<RewardOffer> offers = orb.Offers;
            var options = new ChoiceOption[offers.Count];
            for (int i = 0; i < offers.Count; i++)
            {
                RewardOffer o = offers[i];
                options[i] = new ChoiceOption(o.Title, o.Tag + (o.Kind == RewardKind.Item && o.Level > 1 ? $" · lần {o.Level}" : ""), o.Description, o.Color);
            }
            Show(orb, orb.Kind == RewardKind.Boon ? "Chọn 1 phước lành" : "Chọn 1 vật phẩm", options,
                i => orb.Choose(i, player), () => orb.Close(), cancellable: true, keepOpen: true); // orb tự phát RewardClosed
        }

        private void OnRewardClosed(RewardClosed e)
        {
            if (ReferenceEquals(e.Orb, _owner)) Hide();
        }

        // ---------- Bảng lựa chọn chung ----------
        private void OnChoiceRequested(ChoiceRequested e) =>
            Show(e.Owner, e.Title, e.Options, e.OnChosen, e.OnClosed, e.Cancellable, e.KeepOpen);

        private void OnChoiceClosed(ChoiceClosed e)
        {
            if (ReferenceEquals(e.Owner, _owner)) Hide();
        }

        private void Show(object owner, string title, ChoiceOption[] options, Action<int> onChosen, Action onCancel, bool cancellable, bool keepOpen)
        {
            bool refresh = IsOpen && ReferenceEquals(owner, _owner);
            _owner = owner;
            _onChosen = onChosen;
            _onCancel = onCancel;
            _cancellable = cancellable;
            _keepOpen = keepOpen;
            _title.text = title;
            _hint.text = cancellable ? "Chuột / tay cầm để chọn · Esc / B để đóng" : "Chuột / tay cầm để chọn";

            CardCount = Mathf.Min(options.Length, MaxCards);
            float width = Mathf.Min(_cardSize.x, 1760f / Mathf.Max(1, CardCount) - 30f);
            float height = CardCount > 4 ? _cardSize.y * 0.85f : _cardSize.y;
            float spacing = width + 30f;
            for (int i = 0; i < _cards.Count; i++)
            {
                Card c = _cards[i];
                bool on = i < CardCount;
                c.Button.gameObject.SetActive(on);
                if (!on) continue;
                ChoiceOption o = options[i];
                var rt = (RectTransform)c.Button.transform;
                rt.sizeDelta = new Vector2(width, height);
                rt.anchoredPosition = new Vector2((i - (CardCount - 1) * 0.5f) * spacing, 0f);
                c.Name.text = o.Title;
                c.Tag.text = o.Tag;
                c.Tag.color = o.Color;
                c.Body.text = o.Body;
                c.Border.color = o.Enabled ? o.Color : new Color(0.35f, 0.35f, 0.35f);
                c.Button.interactable = o.Enabled;
                c.Name.alpha = o.Enabled ? 1f : 0.45f;
                c.Body.alpha = o.Enabled ? 1f : 0.45f;
            }
            for (int i = 0; i < CardCount; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnLeft = _cards[(i + CardCount - 1) % CardCount].Button;
                nav.selectOnRight = _cards[(i + 1) % CardCount].Button;
                _cards[i].Button.navigation = nav;
            }

            _root.SetActive(true);
            if (!_gateHeld) { InputGate.Push(); _gateHeld = true; }
            EnsureEventSystem();
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (!refresh || selected == null || !selected.activeInHierarchy)
            {
                Button first = _cards.Find(c => c.Button.gameObject.activeSelf && c.Button.interactable)?.Button ?? _cards[0].Button;
                EventSystem.current?.SetSelectedGameObject(first.gameObject);
            }
        }

        /// <summary>Chọn thẻ (nút bấm, test).</summary>
        public void Choose(int index)
        {
            if (!IsOpen || index < 0 || index >= CardCount || !_cards[index].Button.interactable) return;
            Action<int> cb = _onChosen;
            if (!_keepOpen) Hide();
            // Bảng giữ mở (cửa hàng, quả cầu) do chủ bảng tự gửi lại nội dung mới hoặc tự đóng.
            cb?.Invoke(index);
        }

        public void Cancel()
        {
            if (!IsOpen || !_cancellable) return;
            Action cb = _onCancel;
            object owner = _owner;
            Hide();
            if (owner is RewardOrb orb) orb.Close();
            else cb?.Invoke();
        }

        private void Hide()
        {
            if (_root != null) _root.SetActive(false);
            _owner = null;
            _onChosen = null;
            _onCancel = null;
            ReleaseGate();
        }

        private void ReleaseGate()
        {
            if (!_gateHeld) return;
            _gateHeld = false;
            InputGate.Pop();
        }

        private void Update()
        {
            if (!IsOpen) return;
            bool cancel = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                          || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
            if (cancel) Cancel();
        }

        // ================= Dựng giao diện =================

        private void BuildUi()
        {
            _root = new GameObject("ChoicePanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _root.transform.SetParent(transform, false);
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Image dim = NewImage("Dim", _root.transform, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);

            _title = NewText("Title", _root.transform, 48, FontStyles.Bold, TextAlignmentOptions.Center);
            var tr = _title.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.82f);
            tr.sizeDelta = new Vector2(1400f, 80f);

            _hint = NewText("Hint", _root.transform, 24, FontStyles.Normal, TextAlignmentOptions.Center);
            _hint.color = new Color(1f, 1f, 1f, 0.7f);
            var hr = _hint.rectTransform;
            hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0.14f);
            hr.sizeDelta = new Vector2(1200f, 40f);

            for (int i = 0; i < MaxCards; i++)
            {
                Card c = BuildCard(i);
                var rt = (RectTransform)c.Button.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.48f);
                rt.sizeDelta = _cardSize;
                int index = i;
                c.Button.onClick.AddListener(() => Choose(index));
                _cards.Add(c);
            }
        }

        private Card BuildCard(int i)
        {
            Image border = NewImage("Card" + i, _root.transform, Color.white);
            var button = border.gameObject.AddComponent<Button>();
            button.targetGraphic = border;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.85f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            button.colors = colors;

            Image inner = NewImage("Inner", border.transform, new Color(0.11f, 0.12f, 0.1f, 0.97f));
            Stretch(inner.rectTransform, 6f);

            TextMeshProUGUI name = NewText("Name", inner.transform, 32, FontStyles.Bold, TextAlignmentOptions.Center);
            Place(name.rectTransform, 0.76f, 0.96f);
            name.enableAutoSizing = true;
            name.fontSizeMin = 20;
            name.fontSizeMax = 32;
            TextMeshProUGUI tag = NewText("Tag", inner.transform, 24, FontStyles.Italic, TextAlignmentOptions.Center);
            Place(tag.rectTransform, 0.66f, 0.76f);
            TextMeshProUGUI body = NewText("Body", inner.transform, 24, FontStyles.Normal, TextAlignmentOptions.Top);
            Place(body.rectTransform, 0.06f, 0.63f);
            body.textWrappingMode = TextWrappingModes.Normal;

            return new Card { Button = button, Border = border, Name = name, Tag = tag, Body = body };
        }

        private static void Place(RectTransform rt, float yMin, float yMax)
        {
            rt.anchorMin = new Vector2(0.06f, yMin);
            rt.anchorMax = new Vector2(0.94f, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        private TextMeshProUGUI NewText(string name, Transform parent, float size, FontStyles style, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(es);
        }
    }
}
