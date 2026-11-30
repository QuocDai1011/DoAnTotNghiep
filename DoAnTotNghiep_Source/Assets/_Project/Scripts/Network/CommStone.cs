using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Interaction;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Đá Liên Lạc giữa làng (T16): Tạo phòng (hiện mã 6 ký tự) / Vào phòng (nhập mã) / Rời phòng. Dùng bảng lựa chọn chung;
    /// ô nhập mã do UI hiện qua <see cref="RoomCodeRequested"/>.
    /// </summary>
    public sealed class CommStone : PlayerInteractable
    {
        private static readonly Color StoneColor = new(0.45f, 0.85f, 1f);
        private static readonly Color LeaveColor = new(1f, 0.55f, 0.45f);

        private bool _open;

        private static NetSession Session => NetSession.Instance;

        protected override string Prompt
        {
            get
            {
                if (Session == null) return "Đá Liên Lạc (chưa có kết nối mạng)";
                return Session.Status switch
                {
                    NetStatus.Connecting => "Đá Liên Lạc · đang kết nối...",
                    NetStatus.InRoom when Session.IsShared => $"Bấm E: Đá Liên Lạc (phòng {Session.Code})",
                    _ => "Bấm E: Đá Liên Lạc · chơi cùng bạn bè",
                };
            }
        }

        protected override bool CanInteract => !_open && Session != null && Session.Status != NetStatus.Connecting;

        protected override void OnInteract(GameObject player) => Open();

        public void Open()
        {
            NetSession s = Session;
            if (s == null) return;
            var actions = new List<System.Action>();
            var options = new List<ChoiceOption>();
            if (s.IsShared)
            {
                options.Add(new ChoiceOption("Mã phòng", s.Code, "Đọc mã này cho bạn bè: họ chọn \"Vào phòng\" ở Đá Liên Lạc rồi gõ mã.\n" +
                                                               $"Tối đa {NetSession.MaxPlayers} người. Bấm R để Sẵn sàng.", StoneColor, enabled: false));
                actions.Add(null);
                options.Add(new ChoiceOption("Rời phòng", "Về chơi đơn", "Rời nhóm. Nếu bạn là chủ phòng, quyền chủ phòng chuyển cho người khác.", LeaveColor));
                actions.Add(() => _ = s.Leave());
            }
            else
            {
                if (!string.IsNullOrEmpty(s.RejoinCode))
                {
                    string code = s.RejoinCode;
                    options.Add(new ChoiceOption("Vào lại phòng", code, "Vào lại phòng vừa rời. Nếu nhóm đang ở hầm ngục, bạn xuống thẳng tầng hiện tại, đứng cạnh đồng đội.", StoneColor));
                    actions.Add(() => _ = s.JoinRoom(code));
                }
                options.Add(new ChoiceOption("Tạo phòng", "Co-op", $"Mở phòng mới và nhận mã {RoomCode.Length} ký tự để bạn bè vào cùng (tối đa {NetSession.MaxPlayers} người).", StoneColor));
                actions.Add(() => _ = s.CreateRoom());
                options.Add(new ChoiceOption("Vào phòng", "Nhập mã", "Gõ mã phòng bạn bè đọc cho bạn.", StoneColor));
                actions.Add(AskCode);
                if (!string.IsNullOrEmpty(s.LastError))
                {
                    options.Add(new ChoiceOption("Lần trước", "Lỗi", s.LastError, LeaveColor, enabled: false));
                    actions.Add(null);
                }
            }
            _open = true;
            EventBus.Publish(new ChoiceRequested(this, "Đá Liên Lạc", options.ToArray(), i => actions[i]?.Invoke(),
                cancellable: true, onClosed: () => _open = false));
        }

        private void AskCode()
        {
            _open = true;
            EventBus.Publish(new RoomCodeRequested(code =>
            {
                _open = false;
                if (!string.IsNullOrEmpty(code) && Session != null) _ = Session.JoinRoom(code);
            }, () => _open = false));
        }
    }
}
