using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Interaction
{
    /// <summary>
    /// Dòng nhắc tương tác ở dưới màn hình ("Bấm E để mua đồ"). Vật tương tác gọi <see cref="Request"/> mỗi khung hình
    /// khi người chơi đứng gần; UI đọc <see cref="Current"/> (ưu tiên cao nhất) rồi xóa. Hiện được cả trong bản build release.
    /// </summary>
    public static class InteractPrompt
    {
        private static string s_text;
        private static int s_priority = int.MinValue;
        private static int s_frame = -1;

        public static void Request(string text, int priority = 0)
        {
            int frame = Time.frameCount;
            if (frame != s_frame) { s_frame = frame; s_text = null; s_priority = int.MinValue; }
            if (priority < s_priority) return;
            s_priority = priority;
            s_text = text;
        }

        /// <summary>Lời nhắc của khung hình này hoặc khung trước (UI chạy LateUpdate nên đọc được cả hai).</summary>
        public static string Current => Time.frameCount - s_frame <= 1 ? s_text : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { s_text = null; s_frame = -1; s_priority = int.MinValue; }
    }

    /// <summary>
    /// Vật người chơi đứng gần bấm Tương tác (E / X) được: cửa hàng, suối, cổng... Lớp con chỉ cần ghi đè <see cref="OnInteract"/>.
    /// </summary>
    public abstract class PlayerInteractable : MonoBehaviour
    {
        [SerializeField] protected float _radius = 2f;

        private readonly Dictionary<Health, PlayerController> _controllers = new();

        protected abstract string Prompt { get; }
        protected virtual bool CanInteract => true;
        protected abstract void OnInteract(GameObject player);

        protected virtual void Update()
        {
            if (!CanInteract || InputGate.GameplayBlocked) return;
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsProxy || p.IsDead || !InRange(p.transform.position)) continue;
                InteractPrompt.Request(Prompt);
                if (!_controllers.TryGetValue(p, out PlayerController pc)) _controllers[p] = pc = p.GetComponent<PlayerController>();
                if (pc != null && pc.CurrentInput.IsPressed(PlayerButtons.Interact)) { OnInteract(p.gameObject); return; }
            }
        }

        public bool InRange(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= _radius * _radius;
        }
    }

    /// <summary>Một thẻ trong bảng lựa chọn chung.</summary>
    public struct ChoiceOption
    {
        public string Title;
        public string Tag;
        public string Body;
        public Color Color;
        public bool Enabled;

        public ChoiceOption(string title, string tag, string body, Color color, bool enabled = true)
        {
            Title = title;
            Tag = tag;
            Body = body;
            Color = color;
            Enabled = enabled;
        }
    }

    /// <summary>
    /// Yêu cầu UI hiện bảng lựa chọn (cửa hàng, suối, chọn lớp...). Gameplay không biết UI: chỉ phát sự kiện này.
    /// Gửi lại với cùng <see cref="Owner"/> khi bảng đang mở thì nội dung được cập nhật (cửa hàng sau khi mua).
    /// </summary>
    public readonly struct ChoiceRequested : IEvent
    {
        public readonly object Owner;
        public readonly string Title;
        public readonly ChoiceOption[] Options;
        public readonly Action<int> OnChosen;
        /// <summary>Esc / B đóng được (chọn lớp lúc đầu run thì không).</summary>
        public readonly bool Cancellable;
        /// <summary>Chọn xong vẫn giữ bảng (cửa hàng mua nhiều món).</summary>
        public readonly bool KeepOpen;
        public readonly Action OnClosed;

        public ChoiceRequested(object owner, string title, ChoiceOption[] options, Action<int> onChosen,
            bool cancellable = true, bool keepOpen = false, Action onClosed = null)
        {
            Owner = owner;
            Title = title;
            Options = options;
            OnChosen = onChosen;
            Cancellable = cancellable;
            KeepOpen = keepOpen;
            OnClosed = onClosed;
        }
    }

    /// <summary>Yêu cầu đóng bảng lựa chọn của <see cref="Owner"/>.</summary>
    public readonly struct ChoiceClosed : IEvent
    {
        public readonly object Owner;
        public ChoiceClosed(object owner) => Owner = owner;
    }
}
