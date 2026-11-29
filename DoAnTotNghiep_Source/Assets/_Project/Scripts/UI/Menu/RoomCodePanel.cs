using System;
using MushroomHollow.Core;
using MushroomHollow.Network;
using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MushroomHollow.UI.Menu
{
    /// <summary>
    /// Ô nhập mã phòng co-op (Vào phòng ở Đá Liên Lạc). Nghe <see cref="RoomCodeRequested"/>; Enter = vào, Esc = hủy.
    /// Trong lúc mở thì chặn input gameplay (gõ chữ không làm nhân vật chạy). Dựng bằng code, nằm trên PF_Core_Services.
    /// </summary>
    public sealed class RoomCodePanel : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset _font;

        private GameObject _root;
        private TMP_InputField _field;
        private TextMeshProUGUI _error;
        private Action<string> _onSubmit;
        private Action _onCancel;
        private bool _gateHeld;
        private int _openedFrame;

        public bool IsOpen => _root != null && _root.activeSelf;
        public TMP_InputField Field => _field;

        private void Awake()
        {
            Build();
            _root.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<RoomCodeRequested>(OnRequested);

        private void OnDisable()
        {
            EventBus.Unsubscribe<RoomCodeRequested>(OnRequested);
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
        }

        private void OnRequested(RoomCodeRequested e)
        {
            _onSubmit = e.OnSubmit;
            _onCancel = e.OnCancel;
            _field.text = string.Empty;
            _error.text = string.Empty;
            _openedFrame = Time.frameCount;
            _root.SetActive(true);
            if (!_gateHeld) { InputGate.Push(); _gateHeld = true; }
            EnsureEventSystem();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Time.frameCount == _openedFrame + 1) _field.ActivateInputField(); // khung sau: phím vừa chọn thẻ không lọt vào ô
            Keyboard kb = Keyboard.current;
            if (kb == null || Time.frameCount <= _openedFrame) return;
            if (kb.escapeKey.wasPressedThisFrame) Cancel();
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit(_field.text);
        }

        /// <summary>Gửi mã (test gọi trực tiếp). Mã sai định dạng thì báo ngay, không đóng ô.</summary>
        public void Submit(string text)
        {
            string code = RoomCode.Normalize(text);
            if (!RoomCode.IsValid(code))
            {
                _error.text = $"Mã gồm {RoomCode.Length} ký tự, không có 0, O, 1, I, L.";
                return;
            }
            Close();
            Action<string> cb = _onSubmit;
            _onSubmit = null;
            cb?.Invoke(code);
        }

        public void Cancel()
        {
            Close();
            Action cb = _onCancel;
            _onCancel = null;
            cb?.Invoke();
        }

        private void Close()
        {
            _field.DeactivateInputField();
            _root.SetActive(false);
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
        }

        private void Build()
        {
            _root = UiKit.Canvas("RoomCode", transform, 56, raycast: true);
            UiKit.Rect("Dim", _root.transform, new Color(0f, 0f, 0f, 0.45f), raycast: true).Stretch();
            RectTransform box = UiKit.Rect("Box", _root.transform, new Color(0.07f, 0.1f, 0.13f, 0.96f))
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 300f));
            TextMeshProUGUI title = UiKit.Text("Title", box, _font, 34, TextAlignmentOptions.Center, FontStyles.Bold);
            title.text = "Vào phòng co-op";
            title.color = new Color(0.55f, 0.88f, 1f);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(600f, 44f));

            RectTransform fieldRt = UiKit.Rect("Field", box, new Color(1f, 1f, 1f, 0.1f), raycast: true)
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(420f, 80f));
            RectTransform area = UiKit.Empty("Text Area", fieldRt);
            area.Stretch(10f);
            area.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI placeholder = UiKit.Text("Placeholder", area, _font, 48, TextAlignmentOptions.Center);
            placeholder.text = "ABC234";
            placeholder.color = new Color(1f, 1f, 1f, 0.2f);
            placeholder.rectTransform.Stretch();
            TextMeshProUGUI text = UiKit.Text("Text", area, _font, 48, TextAlignmentOptions.Center, FontStyles.Bold);
            text.characterSpacing = 18f;
            text.rectTransform.Stretch();

            _field = fieldRt.gameObject.AddComponent<TMP_InputField>();
            _field.textViewport = area;
            _field.textComponent = text;
            _field.placeholder = placeholder;
            _field.characterLimit = RoomCode.Length;
            _field.contentType = TMP_InputField.ContentType.Alphanumeric;
            _field.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            _field.onFocusSelectAll = true;
            _field.restoreOriginalTextOnEscape = false;
            _field.onValueChanged.AddListener(v =>
            {
                string up = v.ToUpperInvariant();
                if (up != v) _field.SetTextWithoutNotify(up);
            });
            if (_font != null) _field.fontAsset = _font;

            _error = UiKit.Text("Error", box, _font, 22, TextAlignmentOptions.Center);
            _error.color = new Color(1f, 0.55f, 0.45f);
            _error.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(600f, 30f));
            TextMeshProUGUI hint = UiKit.Text("Hint", box, _font, 20, TextAlignmentOptions.Center);
            hint.text = "Enter: vào phòng · Esc: hủy";
            hint.color = new Color(1f, 1f, 1f, 0.55f);
            hint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(600f, 30f));
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(es);
        }
    }
}
