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
    /// <summary>
    /// NPC ở Làng Giọt Sương (GDD mục 2): bấm E → nếu có đoạn hội thoại mới (giới thiệu, sau khi hạ boss lần đầu) thì kể trước,
    /// rồi mở bảng của NPC (nhiệm vụ, nâng cấp, mở khóa vật phẩm, ghi chép). Mua xong bảng tự cập nhật.
    /// </summary>
    public sealed class VillageNpc : PlayerInteractable
    {
        [SerializeField] private NpcRole _role;
        [SerializeField] private string _displayName = "NPC";

        private bool _open;
        private List<MenuEntry> _entries;

        public NpcRole Role => _role;
        public string DisplayName => _displayName;
        public bool IsOpen => _open;

        protected override string Prompt => $"Bấm E: nói chuyện với {_displayName}";
        protected override bool CanInteract => !_open;

        protected override void OnInteract(GameObject player) => Talk();

        /// <summary>Bắt đầu nói chuyện (test gọi trực tiếp).</summary>
        public void Talk()
        {
            if (_open) return;
            _open = true;
            StoryBeat beat = StoryCatalog.NextFor(_role);
            if (beat == null) { OpenMenu(); return; }
            EventBus.Publish(new DialogueRequested(_displayName, beat.Lines, () =>
            {
                MetaProgress.SetFlag(beat.SeenFlag);
                MetaProgress.Save();
                OpenMenu();
            }));
        }

        private void OpenMenu()
        {
            _open = true;
            GameDatabase db = GameDatabase.Instance;
            _entries = VillageMenus.For(_role, db != null ? db.Items : null);
            var options = new ChoiceOption[_entries.Count];
            for (int i = 0; i < options.Length; i++) options[i] = _entries[i].Option;
            EventBus.Publish(new ChoiceRequested(this, VillageMenus.Title(_role, _displayName), options, OnChosen,
                cancellable: true, keepOpen: true, onClosed: () => _open = false));
        }

        private void OnChosen(int index)
        {
            if (_entries == null || index < 0 || index >= _entries.Count) return;
            if (_entries[index].Act != null && _entries[index].Act()) OpenMenu(); // gửi lại cùng Owner: bảng đang mở được cập nhật
        }

        public void Close()
        {
            EventBus.Publish(new ChoiceClosed(this));
            _open = false;
        }
    }
}
