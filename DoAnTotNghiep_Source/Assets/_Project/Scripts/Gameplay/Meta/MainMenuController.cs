using MushroomHollow.Core;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Interaction;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Gameplay.Meta
{
    /// <summary>
    /// Màn hình chính tối giản (T15, TDD mục 2: MainMenu → chọn khe lưu → Hub): 3 thẻ khe lưu (Bào Tử, số lượt, lớp, thời gian chơi),
    /// khe trống → chơi mới; khe có dữ liệu → Tiếp tục / Xóa khe (hỏi lại). Dùng bảng lựa chọn chung của UI.
    /// Làm đẹp + cài đặt ở T22.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private string _villageScene = "Village";
        [SerializeField] private bool _openOnStart = true;

        private static readonly Color SlotColor = new(0.55f, 0.85f, 0.5f);
        private static readonly Color EmptyColor = new(0.7f, 0.7f, 0.7f);
        private static readonly Color DangerColor = new(1f, 0.45f, 0.4f);

        /// <summary>Thư mục khe lưu (test đổi sang thư mục tạm). Rỗng = persistentDataPath.</summary>
        public static string DirectoryOverride { get; set; }

        private void Start()
        {
            if (_openOnStart) ShowSlots();
        }

        private static SaveService Service(int slot) => new(slot, DirectoryOverride);

        public void ShowSlots()
        {
            var options = new ChoiceOption[SaveService.SlotCount + 1];
            for (int i = 0; i < SaveService.SlotCount; i++) options[i] = SlotCard(Service(i + 1).Peek());
            options[SaveService.SlotCount] = new ChoiceOption("Thoát game", "", "Đóng Mushroom Hollow.", DangerColor);
            EventBus.Publish(new ChoiceRequested(this, "Chọn khe lưu", options, OnSlotChosen, cancellable: false));
        }

        public static ChoiceOption SlotCard(SlotInfo info)
        {
            if (!info.Exists || info.Data == null)
                return new ChoiceOption($"Khe {info.Slot}", "Trống", "Bắt đầu hành trình mới ở Làng Giọt Sương.", EmptyColor);
            MetaSave d = info.Data;
            int minutes = Mathf.FloorToInt(d.PlayTimeSeconds / 60f);
            string cls = ClassName(d.SelectedClassId);
            string body = $"{Get(d, "runs")} lượt chơi · phá đảo {Get(d, "wins")} · tầng sâu nhất {Get(d, "best_floor")}\n" +
                          $"Lớp: {cls} · Thời gian chơi: {minutes / 60}g{minutes % 60:00}p" +
                          (string.IsNullOrEmpty(d.LastSavedUtc) ? "" : $"\nLưu lần cuối: {d.LastSavedUtc} UTC") +
                          (info.FromBackup ? "\n(đã khôi phục từ bản sao lưu)" : "");
            return new ChoiceOption($"Khe {info.Slot}", $"{d.Spores} Bào Tử", body, SlotColor);
        }

        private void OnSlotChosen(int index)
        {
            if (index >= SaveService.SlotCount) { Quit(); return; }
            int slot = index + 1;
            SlotInfo info = Service(slot).Peek();
            if (!info.Exists) { StartSlot(slot); return; }
            EventBus.Publish(new ChoiceRequested(this, $"Khe {slot}", new[]
            {
                new ChoiceOption("Tiếp tục", $"{info.Data.Spores} Bào Tử", "Về Làng Giọt Sương với tiến trình đã lưu.", SlotColor),
                new ChoiceOption("Xóa khe", "Không hoàn tác được", "Xóa toàn bộ tiến trình của khe này.", DangerColor),
                new ChoiceOption("Quay lại", "", "Chọn khe khác.", EmptyColor),
            }, i =>
            {
                if (i == 0) StartSlot(slot);
                else if (i == 1) ConfirmDelete(slot);
                else ShowSlots();
            }, cancellable: false));
        }

        private void ConfirmDelete(int slot)
        {
            EventBus.Publish(new ChoiceRequested(this, $"Xóa khe {slot}?", new[]
            {
                new ChoiceOption("Xóa vĩnh viễn", "", "Bào Tử, nâng cấp, nhiệm vụ, bộ sưu tập của khe này sẽ mất.", DangerColor),
                new ChoiceOption("Không xóa", "", "Quay lại danh sách khe.", EmptyColor),
            }, i =>
            {
                if (i == 0) Service(slot).Delete();
                ShowSlots();
            }, cancellable: false));
        }

        /// <summary>Chọn khe rồi vào làng (MainMenu → Hub). Khe trống thì tạo file ngay.</summary>
        public void StartSlot(int slot)
        {
            if (string.IsNullOrEmpty(DirectoryOverride)) MetaProgress.UseSlot(slot);
            else MetaProgress.UseStore(Service(slot));
            MetaProgress.Save();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.MainMenu && gm.RequestState(GameState.Hub)) return;
            if (Application.CanStreamedLevelBeLoaded(_villageScene)) SceneManager.LoadScene(_villageScene);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static int Get(MetaSave d, string key) => d.Counters != null && d.Counters.TryGetValue(key, out int v) ? v : 0;

        private static string ClassName(string id)
        {
            if (string.IsNullOrEmpty(id) || GameDatabase.Instance == null) return "chưa chọn";
            ClassDefinition c = GameDatabase.Instance.Find<ClassDefinition>(id);
            return c != null ? c.DisplayName : "chưa chọn";
        }
    }
}
