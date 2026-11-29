using MushroomHollow.Core;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomHollow.UI.Hud
{
    /// <summary>
    /// HUD trong trận (GDD mục 10): máu + năng lượng + Hạt Vàng + Bào Tử trong kho (góc trên trái), 4 ô hành động có đồng hồ hồi chiêu
    /// (dưới giữa), dòng nhắc tương tác (dưới), bảng hướng dẫn phím (phím H; tự hiện 8 s đầu run).
    /// Tự tìm người chơi đầu tiên trong CombatRegistry; chỉ đọc dữ liệu, không đụng logic chiến đấu.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        private static readonly string[] SlotKeys = { "Chuột trái", "Chuột phải", "Space", "Q" };

        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private float _helpAutoShowSeconds = 8f;

        private GameObject _root;
        private RectTransform _hpFill, _energyFill;
        private TextMeshProUGUI _className, _hpText, _energyText, _goldText, _prompt, _help;
        private readonly SlotView[] _slots = new SlotView[4];
        private Health _player;
        private PlayerEnergy _energy;
        private AbilityRunner _runner;
        private Wallet _wallet;
        private PlayerClass _class;
        private float _helpUntil;

        private sealed class SlotView
        {
            public RectTransform Root, Cooldown;
            public TextMeshProUGUI Key, Name, Timer;
            public UnityEngine.UI.Image Frame;
        }

        public bool IsBound => _player != null;
        public string PromptText => _prompt != null && _prompt.gameObject.activeSelf ? _prompt.text : null;

        private void Awake() => Build();

        private void LateUpdate()
        {
            if (_player == null) Bind();
            bool show = _player != null;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            // Máu + năng lượng + vàng
            UiKit.SetFill(_hpFill, _player.Normalized);
            _hpText.text = $"{_player.Current} / {_player.Max}";
            if (_energy != null)
            {
                UiKit.SetFill(_energyFill, _energy.Normalized);
                _energyFill.GetComponent<UnityEngine.UI.Image>().color = EnergyColor(_energy.Type);
                _energyText.text = $"{EnergyName(_energy.Type)} {_energy.Current:0}/{_energy.Max:0}";
            }
            if (_wallet != null) _goldText.text = $"Hạt Vàng: {_wallet.Gold}   <color=#d9b3ff>Bào Tử: {Gameplay.Meta.MetaProgress.Spores}</color>";
            _className.text = _class != null && _class.Current != null ? _class.Current.DisplayName : "";

            // 4 ô
            for (int i = 0; i < _slots.Length; i++) UpdateSlot(i);

            // Dòng nhắc
            string p = InteractPrompt.Current;
            bool hasPrompt = !string.IsNullOrEmpty(p) && !InputGate.GameplayBlocked;
            if (_prompt.gameObject.activeSelf != hasPrompt) _prompt.gameObject.SetActive(hasPrompt);
            if (hasPrompt) _prompt.text = p;

            // Hướng dẫn phím
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) _helpUntil = _help.gameObject.activeSelf ? 0f : float.PositiveInfinity;
            bool help = Time.unscaledTime < _helpUntil;
            if (_help.gameObject.activeSelf != help) _help.gameObject.SetActive(help);
        }

        private void Bind()
        {
            _player = CombatRegistry.LocalPlayer;
            if (_player == null) return;
            _energy = _player.GetComponent<PlayerEnergy>();
            _runner = _player.GetComponent<AbilityRunner>();
            _wallet = _player.GetComponent<Wallet>();
            _class = _player.GetComponent<PlayerClass>();
            _helpUntil = Time.unscaledTime + _helpAutoShowSeconds;
        }

        private void UpdateSlot(int i)
        {
            SlotView v = _slots[i];
            var slot = (AbilitySlot)i;
            if (slot == AbilitySlot.Primary)
            {
                v.Name.text = PrimaryName(_class != null && _class.Current != null ? _class.Current.Primary : PrimaryAttackKind.SwordCombo);
                v.Cooldown.gameObject.SetActive(false);
                v.Timer.text = "";
                v.Frame.color = new Color(0.9f, 0.9f, 0.9f, 0.9f);
                return;
            }
            AbilityDefinition a = _runner != null ? _runner.Get(slot) : null;
            ChargeCooldown cd = _runner != null ? _runner.CooldownOf(slot) : null;
            if (a == null || cd == null)
            {
                v.Name.text = "-";
                v.Cooldown.gameObject.SetActive(false);
                v.Timer.text = "";
                return;
            }
            v.Name.text = a.DisplayName;
            bool running = _runner.Running == a;
            bool cooling = !cd.IsReady;
            bool noEnergy = _energy != null && !_energy.Has(a.EnergyCost);
            float remain01 = cooling ? 1f - cd.Progress01 : noEnergy ? 1f - (_energy != null ? _energy.Current / Mathf.Max(1f, a.EnergyCost) : 0f) : 0f;
            v.Cooldown.gameObject.SetActive(remain01 > 0.001f);
            v.Cooldown.anchorMax = new Vector2(1f, Mathf.Clamp01(remain01));
            v.Timer.text = cooling ? cd.RemainingTime.ToString("0.0") : noEnergy ? $"{a.EnergyCost:0}" : cd.MaxCharges > 1 ? $"×{cd.Charges}" : "";
            v.Frame.color = running ? new Color(1f, 0.85f, 0.3f) : cooling || noEnergy ? new Color(0.45f, 0.45f, 0.45f, 0.9f) : new Color(0.9f, 0.9f, 0.9f, 0.9f);
        }

        private static string PrimaryName(PrimaryAttackKind k) => k switch
        {
            PrimaryAttackKind.Bow => "Bắn Tên",
            PrimaryAttackKind.FireflyBeam => "Tia Đom Đóm",
            _ => "Chém",
        };

        private static string EnergyName(EnergyType t) => t switch { EnergyType.Rage => "Nộ", EnergyType.Focus => "Tập Trung", _ => "Mana" };

        private static Color EnergyColor(EnergyType t) => t switch
        {
            EnergyType.Rage => new Color(0.95f, 0.45f, 0.2f),
            EnergyType.Focus => new Color(0.45f, 0.9f, 0.4f),
            _ => new Color(0.35f, 0.6f, 1f),
        };

        // ================= Dựng giao diện =================

        private void Build()
        {
            _root = UiKit.Canvas("HUD", transform, 10, raycast: false);
            Transform r = _root.transform;

            // Góc trên trái: tên lớp, máu, năng lượng, vàng.
            RectTransform panel = UiKit.Empty("Vitals", r).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(460f, 150f));
            _className = UiKit.Text("Class", panel, _font, 26, TextAlignmentOptions.Left, FontStyles.Bold);
            _className.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(460f, 34f));
            _hpFill = UiKit.Bar("HP", panel, new Color(0.2f, 0.05f, 0.05f), new Color(0.85f, 0.2f, 0.2f), out RectTransform hpFrame);
            hpFrame.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -38f), new Vector2(420f, 30f));
            _hpText = UiKit.Text("HPText", hpFrame, _font, 20, TextAlignmentOptions.Center, FontStyles.Bold);
            _hpText.rectTransform.Stretch();
            _energyFill = UiKit.Bar("Energy", panel, new Color(0.08f, 0.08f, 0.12f), Color.cyan, out RectTransform enFrame);
            enFrame.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -74f), new Vector2(340f, 22f));
            _energyText = UiKit.Text("EnergyText", enFrame, _font, 16, TextAlignmentOptions.Center);
            _energyText.rectTransform.Stretch();
            _goldText = UiKit.Text("Gold", panel, _font, 24, TextAlignmentOptions.Left, FontStyles.Bold);
            _goldText.color = new Color(1f, 0.85f, 0.3f);
            _goldText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -104f), new Vector2(400f, 32f));

            // Dưới giữa: 4 ô hành động.
            RectTransform bar = UiKit.Empty("AbilityBar", r).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(4 * 150f, 110f));
            for (int i = 0; i < 4; i++)
            {
                var v = new SlotView();
                RectTransform frame = UiKit.Rect("Slot" + i, bar, Color.white);
                frame.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 150f + 6f, 0f), new Vector2(138f, 104f));
                v.Frame = frame.GetComponent<UnityEngine.UI.Image>();
                RectTransform inner = UiKit.Rect("Inner", frame, new Color(0.08f, 0.09f, 0.08f, 0.92f)).Stretch(3f);
                v.Cooldown = UiKit.Rect("Cooldown", inner, new Color(0f, 0f, 0f, 0.6f));
                v.Cooldown.anchorMin = Vector2.zero;
                v.Cooldown.anchorMax = Vector2.one;
                v.Cooldown.offsetMin = v.Cooldown.offsetMax = Vector2.zero;
                v.Key = UiKit.Text("Key", inner, _font, 17, TextAlignmentOptions.Top);
                v.Key.color = new Color(1f, 1f, 1f, 0.65f);
                v.Key.text = SlotKeys[i];
                v.Key.rectTransform.Stretch(4f);
                v.Name = UiKit.Text("Name", inner, _font, 20, TextAlignmentOptions.Center, FontStyles.Bold);
                v.Name.textWrappingMode = TextWrappingModes.Normal;
                v.Name.enableAutoSizing = true;
                v.Name.fontSizeMin = 13;
                v.Name.fontSizeMax = 20;
                v.Name.rectTransform.Stretch(6f);
                v.Timer = UiKit.Text("Timer", inner, _font, 22, TextAlignmentOptions.Bottom, FontStyles.Bold);
                v.Timer.color = new Color(1f, 0.9f, 0.5f);
                v.Timer.rectTransform.Stretch(4f);
                v.Root = frame;
                _slots[i] = v;
            }

            // Dòng nhắc tương tác.
            _prompt = UiKit.Text("Prompt", r, _font, 28, TextAlignmentOptions.Center, FontStyles.Bold);
            _prompt.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(700f, 46f));
            _prompt.outlineWidth = 0.25f;
            _prompt.outlineColor = Color.black;
            _prompt.gameObject.SetActive(false);

            // Bảng hướng dẫn phím (H).
            _help = UiKit.Text("Help", r, _font, 20, TextAlignmentOptions.TopLeft);
            _help.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(420f, 270f));
            _help.text =
                "<b>Điều khiển</b>  (H để ẩn/hiện)\n" +
                "WASD: di chuyển · Chuột: ngắm\n" +
                "Chuột trái: đòn thường (giữ)\n" +
                "Chuột phải: kỹ năng · Space: lướt/né\n" +
                "Q: chiêu cuối (cần đầy năng lượng)\n" +
                "E: tương tác (quả cầu thưởng, cửa hàng, cổng)\n" +
                "Tay cầm: cần trái/phải, RT, LT, A, RB, X";
            _help.outlineWidth = 0.2f;
            _help.outlineColor = Color.black;
        }
    }
}
