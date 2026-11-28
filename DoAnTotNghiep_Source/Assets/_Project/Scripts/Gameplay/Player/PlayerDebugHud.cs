using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// Bảng thông số nhân vật (chỉ trong Editor và Development Build): tốc độ, lượt lướt,
    /// trạng thái bất tử, chế độ ngắm. Dùng để kiểm tra T2 khi chưa có HUD thật.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDebugHud : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private bool _visible = true;

        private PlayerController _controller;
        private DashAbility _dash;
        private Invulnerability _invulnerability;
        private GUIStyle _style;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _dash = GetComponent<DashAbility>();
            _invulnerability = GetComponent<Invulnerability>();
        }

        private void OnGUI()
        {
            if (!MushroomHollow.Core.DebugOverlay.Visible) return; // F1 bật/tắt
            if (!_visible || _controller == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };

            PlayerInputData input = _controller.CurrentInput;
            Vector3 v = _controller.Velocity;
            float speed = new Vector2(v.x, v.z).magnitude;

            GUILayout.BeginArea(new Rect(10f, 10f, 300f, 170f), GUI.skin.box);
            GUILayout.Label("<b>Player (debug T2)</b>", _style);
            GUILayout.Label($"Speed: {speed:0.00} m/s", _style);
            if (_dash != null)
            {
                var c = _dash.Charges;
                GUILayout.Label($"Dash: {c.Charges}/{c.MaxCharges}  cooldown {c.RemainingTime:0.0}s", _style);
            }
            bool inv = _invulnerability != null && _invulnerability.IsInvulnerable;
            GUILayout.Label(inv ? "<color=yellow>INVULNERABLE</color>" : "Vulnerable", _style);
            GUILayout.Label($"Aim: {(input.IsStickAim ? "Gamepad stick" : "Mouse")}", _style);
            GUILayout.Label($"Dashing: {_controller.IsDashing}", _style);
            GUILayout.EndArea();
        }
#endif
    }
}
