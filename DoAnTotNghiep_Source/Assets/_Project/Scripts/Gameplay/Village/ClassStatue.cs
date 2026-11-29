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
    /// <summary>Tượng Cây Mẹ: chọn lớp nhân vật trước khi xuống hầm (lưu vào tiến trình, run sau dùng luôn lớp này).</summary>
    public sealed class ClassStatue : PlayerInteractable
    {
        private bool _open;

        protected override string Prompt
        {
            get
            {
                string id = MetaProgress.SelectedClassId;
                ClassDefinition c = string.IsNullOrEmpty(id) || GameDatabase.Instance == null ? null : GameDatabase.Instance.Find<ClassDefinition>(id);
                return c != null ? $"Bấm E: đổi lớp nhân vật (đang là {c.DisplayName})" : "Bấm E: chọn lớp nhân vật";
            }
        }

        protected override bool CanInteract => !_open;

        protected override void OnInteract(GameObject player) => Open(player, null);

        /// <summary>Mở bảng chọn lớp. <paramref name="then"/>: việc làm tiếp sau khi chọn (cổng hầm ngục).</summary>
        public void Open(GameObject player, System.Action then)
        {
            ChoiceOption[] options = RunManager.ClassOptions(out List<ClassDefinition> classes);
            if (options.Length == 0) { then?.Invoke(); return; }
            _open = true;
            EventBus.Publish(new ChoiceRequested(this, "Tượng Cây Mẹ · Chọn lớp nhân vật", options, i =>
            {
                Choose(player, classes[i]);
                then?.Invoke();
            }, cancellable: then == null, onClosed: () => _open = false));
        }

        public static void Choose(GameObject player, ClassDefinition cls)
        {
            if (cls == null) return;
            MetaProgress.SelectedClassId = cls.Id;
            if (player != null && player.TryGetComponent(out PlayerClass pc) && pc.Current != cls) pc.Apply(cls);
        }
    }
}
