namespace MushroomHollow.Core
{
    /// <summary>Trạng thái lớn của game (TDD mục 2, bảng "Trạng thái game").</summary>
    public enum GameState
    {
        Boot = 0,
        MainMenu = 1,
        Hub = 2,        // làng (scene Village)
        Run = 3,        // trong hầm ngục (scene Dungeon hoặc Sandbox_*)
        RunSummary = 4, // lớp phủ kết thúc run, vẫn ở scene Dungeon
        Paused = 5,     // lớp phủ tạm dừng, chỉ khi chơi đơn
    }

    /// <summary>Phát ra mỗi khi <see cref="GameManager"/> đổi trạng thái.</summary>
    public readonly struct GameStateChanged : IEvent
    {
        public readonly GameState Previous;
        public readonly GameState Current;

        public GameStateChanged(GameState previous, GameState current)
        {
            Previous = previous;
            Current = current;
        }
    }

    /// <summary>Luật chuyển trạng thái, viết thành hàm thuần để test được (không cần MonoBehaviour).</summary>
    public static class GameStateRules
    {
        public static bool CanTransition(GameState from, GameState to)
        {
            if (from == to) return false;
            switch (from)
            {
                case GameState.Boot:       return to == GameState.MainMenu;
                case GameState.MainMenu:   return to == GameState.Hub;
                case GameState.Hub:        return to == GameState.Run || to == GameState.MainMenu;
                case GameState.Run:        return to == GameState.RunSummary || to == GameState.Paused;
                case GameState.RunSummary: return to == GameState.Hub;
                // Từ menu tạm dừng: chơi tiếp, bỏ run (sang bảng kết thúc), hoặc về màn hình chính.
                case GameState.Paused:     return to == GameState.Run || to == GameState.RunSummary || to == GameState.MainMenu;
                default:                   return false;
            }
        }

        /// <summary>Trạng thái chỉ là lớp phủ, không cần nạp scene mới.</summary>
        public static bool IsOverlay(GameState state) => state == GameState.Paused || state == GameState.RunSummary;
    }
}
