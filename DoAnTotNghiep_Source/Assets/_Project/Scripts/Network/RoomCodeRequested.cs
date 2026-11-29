using System;
using MushroomHollow.Core;

namespace MushroomHollow.Network
{
    /// <summary>Yêu cầu UI hiện ô nhập mã phòng (Vào phòng ở Đá Liên Lạc). Gửi null cho OnSubmit nghĩa là hủy.</summary>
    public readonly struct RoomCodeRequested : IEvent
    {
        public readonly Action<string> OnSubmit;
        public readonly Action OnCancel;

        public RoomCodeRequested(Action<string> onSubmit, Action onCancel)
        {
            OnSubmit = onSubmit;
            OnCancel = onCancel;
        }
    }
}
