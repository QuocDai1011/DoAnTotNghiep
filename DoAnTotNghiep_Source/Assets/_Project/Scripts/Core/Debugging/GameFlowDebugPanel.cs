using UnityEngine;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Bảng gỡ lỗi nhỏ (chỉ có trong Editor và Development Build): xem trạng thái game
    /// và bấm nút để chuyển trạng thái. Dùng để kiểm tra GameManager khi chưa có menu thật.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameFlowDebugPanel : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private bool _expanded;

        private static readonly GameState[] s_allStates =
        {
            GameState.MainMenu, GameState.Hub, GameState.Run, GameState.RunSummary, GameState.Paused,
        };

        private void OnGUI()
        {
            if (!MushroomHollow.Core.DebugOverlay.Visible) return; // F1 bật/tắt
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            const float width = 210f;
            var area = new Rect(Screen.width - width - 10f, 10f, width, _expanded ? 230f : 30f);
            GUILayout.BeginArea(area, GUI.skin.box);

            if (GUILayout.Button(_expanded ? "Debug: Game Flow  [-]" : "Debug: Game Flow  [+]"))
                _expanded = !_expanded;

            if (_expanded)
            {
                GUILayout.Label($"State: {gm.State}{(gm.IsTransitioning ? " (loading...)" : "")}");
                GUILayout.Label($"Time scale: {Time.timeScale:0.##}");
                foreach (GameState s in s_allStates)
                {
                    GUI.enabled = GameStateRules.CanTransition(gm.State, s) && !gm.IsTransitioning;
                    if (GUILayout.Button($"-> {s}")) gm.RequestState(s);
                }
                GUI.enabled = true;
            }

            GUILayout.EndArea();
        }
#endif
    }
}
