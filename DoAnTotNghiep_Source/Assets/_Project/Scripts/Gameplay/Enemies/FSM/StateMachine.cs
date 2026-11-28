using System;
using System.Collections.Generic;

namespace MushroomHollow.Gameplay.Enemies.FSM
{
    /// <summary>Một trạng thái của FSM (TDD mục 5): mỗi trạng thái là một lớp riêng.</summary>
    public interface IState
    {
        void Enter();
        void Tick(float dt);
        void Exit();
    }

    /// <summary>
    /// Máy trạng thái hữu hạn theo TDD mục 5: điều kiện chuyển khai báo thành bảng,
    /// không viết if rải rác trong từng trạng thái.
    /// - <see cref="AddAny"/>: chuyển từ MỌI trạng thái (Choáng, Chết), xét trước.
    /// - <see cref="AddTransition"/>: chuyển từ một trạng thái cụ thể, xét theo thứ tự khai báo.
    /// Class C# thuần, không phụ thuộc Unity nên test EditMode trực tiếp được.
    /// </summary>
    public sealed class StateMachine
    {
        private readonly List<(IState from, IState to, Func<bool> when)> _transitions = new();
        private readonly List<(IState to, Func<bool> when)> _anyTransitions = new();

        public IState Current { get; private set; }

        /// <summary>(trạng thái cũ, trạng thái mới). Dùng cho debug và giải phóng "vé" tấn công.</summary>
        public event Action<IState, IState> StateChanged;

        public void AddTransition(IState from, IState to, Func<bool> when) => _transitions.Add((from, to, when));

        public void AddAny(IState to, Func<bool> when) => _anyTransitions.Add((to, when));

        /// <summary>Đặt trạng thái đầu (gọi Exit của trạng thái cũ nếu có).</summary>
        public void SetState(IState state) => Change(state);

        /// <summary>Vào lại trạng thái kể cả khi đang ở chính nó (quái lấy lại từ pool bắt đầu lại từ Xuất hiện).</summary>
        public void ForceState(IState state)
        {
            IState previous = Current;
            previous?.Exit();
            Current = state;
            state?.Enter();
            StateChanged?.Invoke(previous, state);
        }

        public void Tick(float dt)
        {
            bool changed = false;
            foreach (var t in _anyTransitions)
            {
                if (t.to != Current && t.when()) { Change(t.to); changed = true; break; }
            }
            if (!changed)
            {
                foreach (var t in _transitions)
                {
                    if (t.from == Current && t.when()) { Change(t.to); break; }
                }
            }
            Current?.Tick(dt);
        }

        private void Change(IState next)
        {
            if (next == Current) return;
            IState previous = Current;
            previous?.Exit();
            Current = next;
            next?.Enter();
            StateChanged?.Invoke(previous, next);
        }
    }
}
