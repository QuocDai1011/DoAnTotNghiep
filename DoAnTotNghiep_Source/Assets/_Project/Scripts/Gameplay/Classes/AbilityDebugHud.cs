using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Abilities.Swordsman;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Classes
{
    /// <summary>
    /// Bảng debug T7 (Editor / Development Build) khi chưa có HUD thật (T10): lớp, máu, năng lượng,
    /// hồi chiêu 4 ô, độ bền khiên, nội tại. Góc dưới bên trái màn hình.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AbilityDebugHud : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private bool _visible = true;

        private PlayerClass _class;
        private AbilityRunner _runner;
        private PlayerEnergy _energy;
        private Health _health;
        private MushroomShield _shield;
        private RootedBodyPassive _rooted;
        private GUIStyle _style;

        private void Awake()
        {
            _class = GetComponent<PlayerClass>();
            _runner = GetComponent<AbilityRunner>();
            _energy = GetComponent<PlayerEnergy>();
            _health = GetComponent<Health>();
            _shield = GetComponent<MushroomShield>();
            _rooted = GetComponent<RootedBodyPassive>();
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) MushroomHollow.Core.DebugOverlay.Visible = !MushroomHollow.Core.DebugOverlay.Visible;
        }

        private void OnGUI()
        {
            if (!MushroomHollow.Core.DebugOverlay.Visible) return; // F1 bật/tắt
            if (!_visible || _runner == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            var sb = new System.Text.StringBuilder();
            string cls = _class != null && _class.Current != null ? _class.Current.DisplayName : "-";
            sb.Append($"<b>{cls}</b>  (phím 1/2/3 đổi lớp)\n");
            if (_health != null) sb.Append($"Máu {_health.Current}/{_health.Max} · Giáp {_health.Armor * 100f:0}%\n");
            if (_energy != null) sb.Append($"{EnergyName(_energy.Type)} {_energy.Current:0}/{_energy.Max:0}{(_energy.Type == EnergyType.Focus ? $" · chuỗi {_energy.Streak}" : "")}\n");
            Slot(sb, "Chuột phải", AbilitySlot.Secondary);
            Slot(sb, "Space", AbilitySlot.Dash);
            Slot(sb, "Q", AbilitySlot.Special);
            if (_shield != null && _shield.enabled)
                sb.Append($"Khiên {_shield.Durability:0}/{_shield.MaxDurability:0}{(_shield.Broken ? " <color=red>VỠ</color>" : _shield.InParryWindow ? " <color=yellow>ĐỠ!</color>" : "")} · đỡ đúng lúc {_shield.ParryCount}\n");
            if (_rooted != null && _rooted.enabled && _rooted.Active) sb.Append("<color=#8f8>Thân Rễ: +20% giáp</color>\n");
            if (TryGetComponent(out Items.Wallet wallet)) sb.Append($"<color=#fd4>Hạt Vàng: {wallet.Gold}</color>\n");
            if (TryGetComponent(out Items.Inventory inv) && inv.Items.Count > 0)
            {
                sb.Append("Vật phẩm: ");
                foreach (var it in inv.Items) sb.Append($"{it.DisplayName}×{inv.StacksOf(it)}  ");
                sb.Append('\n');
            }
            if (TryGetComponent(out Boons.BoonCollection boons) && boons.Boons.Count > 0)
            {
                sb.Append("<color=#c9f>Phước lành: ");
                foreach (var b in boons.Boons) sb.Append($"{b.Definition.DisplayName} c{b.Level}  ");
                sb.Append("</color>\n");
            }
            const float h = 260f;
            GUI.Box(new Rect(10f, Screen.height - h - 10f, 440f, h), GUIContent.none);
            GUI.Label(new Rect(18f, Screen.height - h - 5f, 430f, h - 5f), sb.ToString(), new GUIStyle(_style) { wordWrap = true });
        }

        private void Slot(System.Text.StringBuilder sb, string key, AbilitySlot slot)
        {
            AbilityDefinition a = _runner.Get(slot);
            if (a == null) return;
            ChargeCooldown cd = _runner.CooldownOf(slot);
            string state = _runner.Running == a ? "<color=yellow>đang dùng</color>"
                : cd != null && !cd.IsReady ? $"{cd.RemainingTime:0.0}s"
                : _energy != null && !_energy.Has(a.EnergyCost) ? $"cần {a.EnergyCost:0}"
                : "<color=#8f8>sẵn sàng</color>";
            string charges = cd != null && cd.MaxCharges > 1 ? $" [{cd.Charges}/{cd.MaxCharges}]" : "";
            sb.Append($"{key}: {a.name.Replace("ABL_", "")}{charges} — {state}\n");
        }

        private static string EnergyName(EnergyType t) => t switch
        {
            EnergyType.Rage => "Nộ",
            EnergyType.Focus => "Tập Trung",
            _ => "Mana",
        };
#endif
    }
}
