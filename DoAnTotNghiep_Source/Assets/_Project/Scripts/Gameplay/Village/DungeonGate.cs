using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Run;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Gameplay.Village
{
    /// <summary>Cổng xuống hầm ngục: chưa chọn lớp thì mở bảng chọn lớp trước. Vào run qua GameManager (Hub → Run).</summary>
    public sealed class DungeonGate : PlayerInteractable
    {
        [SerializeField] private ClassStatue _statue;
        [SerializeField] private string _dungeonScene = "Dungeon";

        private bool _entering;

        protected override string Prompt => PartySession.Active ? PartySession.Current.GatePrompt : "Bấm E: xuống hầm ngục";
        protected override bool CanInteract => !_entering;

        protected override void OnInteract(GameObject player)
        {
            if (PartySession.Active)
            {
                // Co-op (T16): chỉ chủ phòng mở cổng, khi mọi người đã sẵn sàng; mỗi người chọn lớp ở Tượng Cây Mẹ trước đó.
                if (!PartySession.Current.CanEnter) return;
                if (string.IsNullOrEmpty(MetaProgress.SelectedClassId) && _statue != null) _statue.Open(player, PartySession.Current.RequestEnter);
                else PartySession.Current.RequestEnter();
                return;
            }
            if (string.IsNullOrEmpty(MetaProgress.SelectedClassId) && _statue != null) _statue.Open(player, Enter);
            else Enter();
        }

        public void Enter()
        {
            if (_entering) return;
            _entering = true;
            if (!EnterDungeon(_dungeonScene)) _entering = false;
        }

        /// <summary>Lưu tiến trình rồi vào run (Hub → Run). Nhóm co-op gọi trên mọi máy khi chủ phòng mở cổng.</summary>
        public static bool EnterDungeon(string scene = "Dungeon")
        {
            MetaProgress.Save();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Hub && gm.RequestState(GameState.Run)) return true;
            if (Application.CanStreamedLevelBeLoaded(scene)) { SceneManager.LoadScene(scene); return true; }
            Debug.LogWarning($"[DungeonGate] Scene '{scene}' chưa có trong Build Settings.");
            return false;
        }
    }
}
