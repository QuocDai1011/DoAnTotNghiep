using System;
using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Core
{
    /// <summary>Đánh dấu một struct là sự kiện của Event Bus. Tên sự kiện dùng thì quá khứ: EnemyKilled, RoomCleared.</summary>
    public interface IEvent { }

    /// <summary>
    /// Kênh giao tiếp lỏng giữa các tầng (TDD mục 2): tầng dưới chỉ báo lên qua sự kiện.
    /// Sự kiện là struct nên Publish không cấp phát bộ nhớ (0 B GC khi chiến đấu).
    /// Danh sách handler được sao chép khi đăng ký/hủy (hiếm), nên an toàn khi
    /// handler tự hủy đăng ký ngay trong lúc đang phát sự kiện.
    /// </summary>
    public static class EventBus
    {
        private static readonly List<Action> s_clearers = new();

        public static void Subscribe<T>(Action<T> handler) where T : struct, IEvent => Channel<T>.Add(handler);

        public static void Unsubscribe<T>(Action<T> handler) where T : struct, IEvent => Channel<T>.Remove(handler);

        public static void Publish<T>(in T evt) where T : struct, IEvent => Channel<T>.Publish(evt);

        public static int SubscriberCount<T>() where T : struct, IEvent => Channel<T>.Count;

        /// <summary>Xóa toàn bộ handler của mọi loại sự kiện.</summary>
        public static void ClearAll()
        {
            for (int i = 0; i < s_clearers.Count; i++) s_clearers[i]();
        }

        // Khi tắt "Domain Reload" lúc vào Play Mode, biến static không tự reset; dọn sạch ở đây.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode() => ClearAll();

        private static class Channel<T> where T : struct, IEvent
        {
            private static Action<T>[] s_handlers = Array.Empty<Action<T>>();
            private static bool s_registered;

            public static int Count => s_handlers.Length;

            public static void Add(Action<T> handler)
            {
                if (handler == null) throw new ArgumentNullException(nameof(handler));
                if (Array.IndexOf(s_handlers, handler) >= 0) return; // không đăng ký trùng

                if (!s_registered)
                {
                    s_registered = true;
                    s_clearers.Add(Clear);
                }

                var next = new Action<T>[s_handlers.Length + 1];
                Array.Copy(s_handlers, next, s_handlers.Length);
                next[^1] = handler;
                s_handlers = next;
            }

            public static void Remove(Action<T> handler)
            {
                int index = Array.IndexOf(s_handlers, handler);
                if (index < 0) return;

                var next = new Action<T>[s_handlers.Length - 1];
                if (index > 0) Array.Copy(s_handlers, 0, next, 0, index);
                if (index < s_handlers.Length - 1) Array.Copy(s_handlers, index + 1, next, index, s_handlers.Length - index - 1);
                s_handlers = next;
            }

            public static void Publish(in T evt)
            {
                var handlers = s_handlers; // ảnh chụp: thêm/bớt trong lúc phát không ảnh hưởng vòng lặp này
                for (int i = 0; i < handlers.Length; i++)
                {
                    try
                    {
                        handlers[i](evt);
                    }
                    catch (Exception ex)
                    {
                        // Một handler lỗi không được làm hỏng các handler còn lại.
                        Debug.LogException(ex);
                    }
                }
            }

            private static void Clear() => s_handlers = Array.Empty<Action<T>>();
        }
    }
}
