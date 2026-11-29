using System;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Village;
using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomHollow.UI.Dialogue
{
    /// <summary>
    /// Khung hội thoại ở dưới màn hình (GDD mục 2: hội thoại ngắn ở làng, không có cutscene dài).
    /// Nghe <see cref="DialogueRequested"/>; bấm E / Space / chuột trái / A để qua câu, hết câu thì gọi OnFinished.
    /// Trong lúc hiện thì chặn input gameplay (<see cref="InputGate"/>). Dựng bằng code, nằm trên PF_Core_Services.
    /// </summary>
    public sealed class DialoguePanel : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset _font;

        private GameObject _root;
        private TextMeshProUGUI _speaker, _line, _hint;
        private string[] _lines;
        private int _index;
        private Action _onFinished;
        private int _openedFrame;
        private bool _gateHeld;

        public bool IsOpen => _root != null && _root.activeSelf;
        public string CurrentLine => IsOpen && _lines != null && _index < _lines.Length ? _lines[_index] : null;

        private void Awake()
        {
            Build();
            _root.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<DialogueRequested>(OnRequested);

        private void OnDisable()
        {
            EventBus.Unsubscribe<DialogueRequested>(OnRequested);
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
        }

        private void OnRequested(DialogueRequested e)
        {
            if (e.Lines == null || e.Lines.Length == 0) { e.OnFinished?.Invoke(); return; }
            _lines = e.Lines;
            _index = 0;
            _onFinished = e.OnFinished;
            _speaker.text = e.Speaker;
            _line.text = _lines[0];
            _openedFrame = Time.frameCount;
            _root.SetActive(true);
            if (!_gateHeld) { InputGate.Push(); _gateHeld = true; }
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedFrame) return; // phím E mở hội thoại không tính là "qua câu"
            bool next = (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame
                                                      || Keyboard.current.enterKey.wasPressedThisFrame))
                        || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                        || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
            if (next) Advance();
        }

        /// <summary>Qua câu kế tiếp (test gọi trực tiếp).</summary>
        public void Advance()
        {
            if (!IsOpen) return;
            _index++;
            if (_index < _lines.Length) { _line.text = _lines[_index]; return; }
            _root.SetActive(false);
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
            Action done = _onFinished;
            _onFinished = null;
            done?.Invoke();
        }

        private void Build()
        {
            _root = UiKit.Canvas("Dialogue", transform, 55, raycast: false);
            RectTransform box = UiKit.Rect("Box", _root.transform, new Color(0.08f, 0.1f, 0.07f, 0.92f))
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1200f, 210f));
            _speaker = UiKit.Text("Speaker", box, _font, 30, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _speaker.color = new Color(0.65f, 0.95f, 0.55f);
            _speaker.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -16f), new Vector2(1100f, 40f));
            _line = UiKit.Text("Line", box, _font, 28, TextAlignmentOptions.TopLeft);
            _line.textWrappingMode = TextWrappingModes.Normal;
            _line.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -62f), new Vector2(1140f, 110f));
            _hint = UiKit.Text("Hint", box, _font, 20, TextAlignmentOptions.BottomRight);
            _hint.color = new Color(1f, 1f, 1f, 0.55f);
            _hint.text = "E / Space: tiếp >";
            _hint.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 12f), new Vector2(400f, 30f));
        }
    }
}
