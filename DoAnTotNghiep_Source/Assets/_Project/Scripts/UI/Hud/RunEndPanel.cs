using MushroomHollow.Core;
using MushroomHollow.Gameplay.Run;
using MushroomHollow.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MushroomHollow.UI.Hud
{
    /// <summary>
    /// Màn kết thúc run (GDD mục 10): "HOÀN THÀNH" hoặc "GỤC NGÃ", thời gian, số quái hạ, tầng đạt, Bào Tử nhận
    /// (100% khi thắng, 60% khi gục ngã) và tổng trong kho, Hạt Vàng, vật phẩm/phước lành; nút Chơi lại / Về làng.
    /// Hiện đường dẫn file log CSV để người tổ chức playtest thu thập.
    /// </summary>
    public sealed class RunEndPanel : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset _font;

        private GameObject _root;
        private TextMeshProUGUI _title, _stats, _log;
        private Button _retry;

        public bool IsOpen => _root != null && _root.activeSelf;
        public string StatsText => _stats != null ? _stats.text : "";

        private void Awake()
        {
            Build();
            _root.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<RunEnded>(OnRunEnded);
        private void OnDisable() => EventBus.Unsubscribe<RunEnded>(OnRunEnded);

        private void OnRunEnded(RunEnded e)
        {
            RunSummary s = e.Summary;
            _title.text = s.Victory ? "HOÀN THÀNH" : "GỤC NGÃ";
            _title.color = s.Victory ? new Color(0.55f, 1f, 0.5f) : new Color(1f, 0.45f, 0.4f);
            int min = Mathf.FloorToInt(s.DurationSeconds / 60f), sec = Mathf.FloorToInt(s.DurationSeconds % 60f);
            string spores = s.Victory ? $"{s.SporesKept} (100%)" : $"{s.SporesKept} / {s.SporesEarned} (giữ 60%)";
            _stats.text =
                $"Lớp: <b>{s.ClassName}</b>\n" +
                $"Thời gian: <b>{min:00}:{sec:00}</b>\n" +
                $"Tầng đạt: <b>{s.FloorReached}</b> · Phòng đã dọn: <b>{s.RoomsCleared}</b>\n" +
                $"Quái đã hạ: <b>{s.Kills}</b>\n" +
                $"Sát thương gây ra / nhận vào: <b>{s.DamageDealt}</b> / <b>{s.DamageTaken}</b>\n" +
                $"Hạt Vàng nhặt: <b>{s.GoldEarned}</b> · Vật phẩm: <b>{s.Items}</b> · Phước lành: <b>{s.Boons}</b>\n" +
                $"Bào Tử nhận: <b><color=#d9b3ff>{spores}</color></b>" +
                (s.SporesBanked != s.SporesKept ? $" → <b><color=#d9b3ff>+{s.SporesBanked}</color></b> (Phúc Lành Của Rêu)" : "") +
                $" · Trong kho: <b><color=#d9b3ff>{s.SporesTotal}</color></b>" +
                (s.Victory ? "" : $"\nGục ngã vì: {s.CauseOfDeath}");
            _log.text = string.IsNullOrEmpty(e.LogPath) ? "" : $"Đã ghi log: {e.LogPath}";
            _root.SetActive(true);
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(es);
            }
            EventSystem.current?.SetSelectedGameObject(_retry.gameObject);
        }

        /// <summary>Ẩn màn (test; nút Chơi lại/Thoát tự ẩn).</summary>
        public void Hide() => _root.SetActive(false);

        public void Retry()
        {
            _root.SetActive(false);
            if (RunManager.Instance != null) RunManager.Instance.Restart();
        }

        public void Quit()
        {
            if (RunManager.Instance != null) RunManager.Instance.Quit();
        }

        public void ReturnToVillage()
        {
            _root.SetActive(false);
            if (RunManager.Instance != null) RunManager.Instance.ReturnToVillage();
        }

        private void Build()
        {
            _root = UiKit.Canvas("RunEnd", transform, 60, raycast: true);
            UiKit.Rect("Dim", _root.transform, new Color(0f, 0f, 0f, 0.75f), raycast: true).Stretch();
            RectTransform panel = UiKit.Rect("Panel", _root.transform, new Color(0.1f, 0.11f, 0.09f, 0.97f))
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 640f));
            _title = UiKit.Text("Title", panel, _font, 72, TextAlignmentOptions.Center, FontStyles.Bold);
            _title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(860f, 100f));
            _stats = UiKit.Text("Stats", panel, _font, 30, TextAlignmentOptions.TopLeft);
            _stats.textWrappingMode = TextWrappingModes.Normal;
            _stats.lineSpacing = 12f;
            _stats.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(760f, 340f));
            _log = UiKit.Text("Log", panel, _font, 18, TextAlignmentOptions.Center);
            _log.color = new Color(1f, 1f, 1f, 0.5f);
            _log.textWrappingMode = TextWrappingModes.Normal;
            _log.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(860f, 50f));
            _retry = MakeButton(panel, "Chơi lại", new Vector2(-150f, 40f), Retry);
            Button quit = MakeButton(panel, "Về làng", new Vector2(150f, 40f), ReturnToVillage);
            var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = quit, selectOnLeft = quit };
            _retry.navigation = nav;
            quit.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _retry, selectOnRight = _retry };
        }

        private Button MakeButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rt = UiKit.Rect("Button_" + label, parent, new Color(0.3f, 0.45f, 0.25f), raycast: true)
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), pos, new Vector2(240f, 64f));
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = rt.GetComponent<Image>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
            colors.selectedColor = new Color(1.3f, 1.3f, 1.1f);
            b.colors = colors;
            b.onClick.AddListener(onClick);
            TextMeshProUGUI t = UiKit.Text("Label", rt, _font, 30, TextAlignmentOptions.Center, FontStyles.Bold);
            t.text = label;
            t.rectTransform.Stretch();
            return b;
        }
    }
}
