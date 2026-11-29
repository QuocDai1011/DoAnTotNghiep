using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Quản lý trạng thái lớn của game và chuyển scene. Tồn tại suốt game (DontDestroyOnLoad),
    /// được <see cref="CoreBootstrapper"/> tạo trước khi nạp scene đầu tiên.
    /// Các hệ thống khác lắng nghe <see cref="GameStateChanged"/> qua <see cref="EventBus"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Tên scene cho từng trạng thái")]
        [SerializeField] private string _bootScene = "Boot";
        [SerializeField] private string _mainMenuScene = "MainMenu";
        [SerializeField] private string _hubScene = "Village";
        [SerializeField] private string _runScene = "Dungeon";
        [Tooltip("Scene có tên bắt đầu bằng tiền tố này được coi là trạng thái Run (dùng để thử nghiệm).")]
        [SerializeField] private string _sandboxPrefix = "Sandbox_";

        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Boot;
        public bool IsTransitioning { get; private set; }

        /// <summary>Co-op không dừng thời gian; tầng mạng sẽ đặt false khi vào phòng chơi chung.</summary>
        public bool PauseAllowed { get; set; } = true;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Scene được nạp thẳng (không qua <see cref="RequestState"/>: chơi lại run, đường dự phòng, test):
        /// suy lại trạng thái từ tên scene để Hub/Run luôn khớp với scene đang mở.
        /// </summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsTransitioning || mode != LoadSceneMode.Single) return;
            GameState inferred = InferStateFromScene(scene.name);
            if (inferred != GameState.Boot && inferred != State) SetState(inferred);
        }

        private void Start()
        {
            // Bấm Play từ bất kỳ scene nào cũng chạy được: suy ra trạng thái từ scene đang mở.
            string scene = SceneManager.GetActiveScene().name;
            if (scene == _bootScene)
            {
                RequestState(GameState.MainMenu);
                return;
            }
            State = InferStateFromScene(scene);
            EventBus.Publish(new GameStateChanged(GameState.Boot, State));
        }

        /// <summary>Yêu cầu chuyển sang trạng thái mới. Trả về false nếu không hợp lệ.</summary>
        public bool RequestState(GameState next)
        {
            if (IsTransitioning)
            {
                Debug.LogWarning($"[GameManager] Đang chuyển trạng thái, bỏ qua yêu cầu {next}.");
                return false;
            }
            if (!GameStateRules.CanTransition(State, next))
            {
                Debug.LogWarning($"[GameManager] Không thể chuyển {State} → {next}.");
                return false;
            }
            if (next == GameState.Paused && !PauseAllowed)
            {
                return false;
            }

            // Lớp phủ: không đổi scene.
            if (GameStateRules.IsOverlay(next) || (State == GameState.Paused && next == GameState.Run))
            {
                Time.timeScale = next == GameState.Paused ? 0f : 1f;
                SetState(next);
                return true;
            }

            Time.timeScale = 1f;
            string sceneName = SceneFor(next);
            if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning($"[GameManager] Scene '{sceneName}' cho trạng thái {next} chưa có trong Build Settings.");
                return false;
            }
            StartCoroutine(LoadSceneThenSetState(sceneName, next));
            return true;
        }

        /// <summary>Đặt trạng thái khi scene được nạp lại trực tiếp (Chơi lại một run), không qua luật chuyển.</summary>
        public void MarkStateWithoutLoad(GameState state)
        {
            if (State != state) SetState(state);
        }

        private IEnumerator LoadSceneThenSetState(string sceneName, GameState next)
        {
            IsTransitioning = true;
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (op != null && !op.isDone) yield return null;
            IsTransitioning = false;
            SetState(next);
        }

        private void SetState(GameState next)
        {
            GameState previous = State;
            State = next;
            EventBus.Publish(new GameStateChanged(previous, next));
        }

        private string SceneFor(GameState state) => state switch
        {
            GameState.Boot => _bootScene,
            GameState.MainMenu => _mainMenuScene,
            GameState.Hub => _hubScene,
            GameState.Run => _runScene,
            _ => null,
        };

        private GameState InferStateFromScene(string scene)
        {
            if (scene == _mainMenuScene) return GameState.MainMenu;
            if (scene == _hubScene) return GameState.Hub;
            if (scene == _runScene || scene.StartsWith(_sandboxPrefix)) return GameState.Run;
            return GameState.Boot;
        }
    }
}
