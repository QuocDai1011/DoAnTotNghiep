using System;
using System.Collections.Generic;

namespace MushroomHollow.Gameplay.AI.BT
{
    public enum BtStatus : byte { Success, Failure, Running }

    /// <summary>Dữ liệu dùng chung giữa các nút (TDD mục 5: mục tiêu, máu %, phase hiện tại...).</summary>
    public sealed class Blackboard
    {
        private readonly Dictionary<string, object> _values = new();

        public void Set<T>(string key, T value) => _values[key] = value;

        public T Get<T>(string key, T fallback = default) =>
            _values.TryGetValue(key, out object v) && v is T t ? t : fallback;

        public bool Has(string key) => _values.ContainsKey(key);
        public void Remove(string key) => _values.Remove(key);
    }

    /// <summary>
    /// Một nút của cây. Trả về Success / Failure / Running. Lưu trạng thái lần tick gần nhất để cửa sổ BT Debugger tô màu.
    /// </summary>
    public abstract class BtNode
    {
        public string Name;
        public BtStatus LastStatus { get; private set; } = BtStatus.Failure;
        /// <summary>Số thứ tự lần tick cây gần nhất mà nút này được chạy (debugger làm mờ nút không chạy).</summary>
        public int LastTick { get; private set; } = -1;
        protected BehaviorTree Tree { get; private set; }
        public virtual IReadOnlyList<BtNode> Children => Array.Empty<BtNode>();
        private bool _running;

        protected BtNode(string name) => Name = name;

        internal void Attach(BehaviorTree tree)
        {
            Tree = tree;
            foreach (BtNode c in Children) c.Attach(tree);
        }

        public BtStatus Tick(float dt)
        {
            if (!_running) { OnEnter(); _running = true; }
            BtStatus s = OnTick(dt);
            LastStatus = s;
            LastTick = Tree != null ? Tree.TickCount : 0;
            if (s != BtStatus.Running) { _running = false; OnExit(s); }
            return s;
        }

        /// <summary>Ngắt nút đang chạy (nhánh khác được chọn, đổi phase...).</summary>
        public void Abort()
        {
            if (!_running) return;
            _running = false;
            foreach (BtNode c in Children) c.Abort();
            OnAbort();
        }

        protected virtual void OnEnter() { }
        protected abstract BtStatus OnTick(float dt);
        protected virtual void OnExit(BtStatus status) { }
        protected virtual void OnAbort() { }
    }

    /// <summary>
    /// Cây hành vi của boss (TDD mục 5). Tự viết 8 loại nút: Selector, Sequence, Parallel, Inverter, Cooldown,
    /// Condition, Wait, Action. Thời gian của cây do người dùng truyền vào (dt) nên test EditMode được.
    /// Các cây đang chạy được đăng ký vào <see cref="Active"/> để cửa sổ BT Debugger hiển thị.
    /// </summary>
    public sealed class BehaviorTree
    {
        private static readonly List<BehaviorTree> s_active = new();
        public static IReadOnlyList<BehaviorTree> Active => s_active;

        public readonly string Owner;
        public readonly BtNode Root;
        public readonly Blackboard Blackboard = new();
        /// <summary>Đồng hồ riêng của cây (giây), dùng cho Cooldown/Wait.</summary>
        public float Time { get; private set; }
        public int TickCount { get; private set; }

        public BehaviorTree(string owner, BtNode root)
        {
            Owner = owner;
            Root = root;
            root.Attach(this);
        }

        public BtStatus Tick(float dt)
        {
            Time += dt;
            TickCount++;
            return Root.Tick(dt);
        }

        public void Register() { if (!s_active.Contains(this)) s_active.Add(this); }
        public void Unregister() => s_active.Remove(this);

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_active.Clear();
    }

    // ===================== Nút tổ hợp =====================

    /// <summary>Thử từng con theo thứ tự (ưu tiên trước): con đầu tiên không Failure là kết quả. Đánh giá lại từ đầu mỗi tick.</summary>
    public sealed class Selector : BtNode
    {
        private readonly BtNode[] _children;
        private BtNode _running;
        public override IReadOnlyList<BtNode> Children => _children;

        public Selector(string name, params BtNode[] children) : base(name) => _children = children;

        protected override BtStatus OnTick(float dt)
        {
            foreach (BtNode c in _children)
            {
                BtStatus s = c.Tick(dt);
                if (s == BtStatus.Failure) continue;
                if (_running != null && _running != c) _running.Abort(); // nhánh ưu tiên cao hơn chen ngang
                _running = s == BtStatus.Running ? c : null;
                return s;
            }
            _running = null;
            return BtStatus.Failure;
        }

        protected override void OnAbort() => _running = null;
    }

    /// <summary>Chạy lần lượt từng con; con nào Failure thì dừng. Nhớ vị trí con đang Running.</summary>
    public sealed class Sequence : BtNode
    {
        private readonly BtNode[] _children;
        private int _index;
        public override IReadOnlyList<BtNode> Children => _children;

        public Sequence(string name, params BtNode[] children) : base(name) => _children = children;

        protected override void OnEnter() => _index = 0;

        protected override BtStatus OnTick(float dt)
        {
            while (_index < _children.Length)
            {
                BtStatus s = _children[_index].Tick(dt);
                if (s == BtStatus.Running) return BtStatus.Running;
                if (s == BtStatus.Failure) { _index = 0; return BtStatus.Failure; }
                _index++;
            }
            _index = 0;
            return BtStatus.Success;
        }

        protected override void OnAbort() => _index = 0;
    }

    /// <summary>Chạy mọi con cùng lúc. Success khi tất cả Success (hoặc khi một con Success nếu <c>succeedOnAny</c>); Failure khi một con Failure.</summary>
    public sealed class Parallel : BtNode
    {
        private readonly BtNode[] _children;
        private readonly bool _succeedOnAny;
        private readonly BtStatus[] _done;
        public override IReadOnlyList<BtNode> Children => _children;

        public Parallel(string name, bool succeedOnAny, params BtNode[] children) : base(name)
        {
            _children = children;
            _succeedOnAny = succeedOnAny;
            _done = new BtStatus[children.Length];
        }

        protected override void OnEnter()
        {
            for (int i = 0; i < _done.Length; i++) _done[i] = BtStatus.Running;
        }

        protected override BtStatus OnTick(float dt)
        {
            int success = 0;
            for (int i = 0; i < _children.Length; i++)
            {
                if (_done[i] == BtStatus.Running) _done[i] = _children[i].Tick(dt);
                if (_done[i] == BtStatus.Failure) { AbortRunning(); return BtStatus.Failure; }
                if (_done[i] == BtStatus.Success)
                {
                    success++;
                    if (_succeedOnAny) { AbortRunning(); return BtStatus.Success; }
                }
            }
            return success == _children.Length ? BtStatus.Success : BtStatus.Running;
        }

        private void AbortRunning()
        {
            for (int i = 0; i < _children.Length; i++) if (_done[i] == BtStatus.Running) _children[i].Abort();
        }

        protected override void OnAbort() => OnEnter();
    }

    // ===================== Nút trang trí =====================

    /// <summary>Đảo kết quả: Success ↔ Failure (Running giữ nguyên).</summary>
    public sealed class Inverter : BtNode
    {
        private readonly BtNode _child;
        public override IReadOnlyList<BtNode> Children => new[] { _child };

        public Inverter(string name, BtNode child) : base(name) => _child = child;

        protected override BtStatus OnTick(float dt) => _child.Tick(dt) switch
        {
            BtStatus.Success => BtStatus.Failure,
            BtStatus.Failure => BtStatus.Success,
            _ => BtStatus.Running,
        };

        protected override void OnAbort() => _child.Abort();
    }

    /// <summary>Chỉ cho con chạy khi đã hết hồi chiêu; con chạy xong (Success hoặc Failure) thì bắt đầu hồi <see cref="Seconds"/> giây.</summary>
    public sealed class Cooldown : BtNode
    {
        private readonly BtNode _child;
        private float _readyAt;
        private bool _childRunning;
        public float Seconds;
        public override IReadOnlyList<BtNode> Children => new[] { _child };
        public float Remaining => Tree == null ? 0f : Math.Max(0f, _readyAt - Tree.Time);

        public Cooldown(string name, float seconds, BtNode child, float initialDelay = 0f) : base(name)
        {
            _child = child;
            Seconds = seconds;
            _readyAt = initialDelay;
        }

        protected override BtStatus OnTick(float dt)
        {
            if (!_childRunning && Tree.Time < _readyAt) return BtStatus.Failure;
            BtStatus s = _child.Tick(dt);
            _childRunning = s == BtStatus.Running;
            if (!_childRunning) _readyAt = Tree.Time + Seconds;
            return s;
        }

        protected override void OnAbort()
        {
            if (_childRunning) _readyAt = Tree.Time + Seconds; // bị ngắt giữa chừng vẫn tính hồi chiêu
            _childRunning = false;
            _child.Abort();
        }
    }

    // ===================== Nút lá =====================

    /// <summary>Kiểm tra điều kiện: true → Success, false → Failure.</summary>
    public sealed class Condition : BtNode
    {
        private readonly Func<bool> _predicate;
        public Condition(string name, Func<bool> predicate) : base(name) => _predicate = predicate;
        protected override BtStatus OnTick(float dt) => _predicate() ? BtStatus.Success : BtStatus.Failure;
    }

    /// <summary>Chờ <see cref="Seconds"/> giây (Running), rồi Success.</summary>
    public sealed class Wait : BtNode
    {
        private float _elapsed;
        public float Seconds;
        public Wait(string name, float seconds) : base(name) => Seconds = seconds;
        protected override void OnEnter() => _elapsed = 0f;
        protected override BtStatus OnTick(float dt)
        {
            _elapsed += dt;
            return _elapsed >= Seconds ? BtStatus.Success : BtStatus.Running;
        }
    }

    /// <summary>Hành động: hàm trả về trạng thái mỗi tick; có thể kèm hàm bắt đầu và hàm dọn dẹp khi bị ngắt.</summary>
    public sealed class ActionNode : BtNode
    {
        private readonly Func<float, BtStatus> _tick;
        private readonly Action _enter;
        private readonly Action _abort;

        public ActionNode(string name, Func<float, BtStatus> tick, Action enter = null, Action abort = null) : base(name)
        {
            _tick = tick;
            _enter = enter;
            _abort = abort;
        }

        protected override void OnEnter() => _enter?.Invoke();
        protected override BtStatus OnTick(float dt) => _tick(dt);
        protected override void OnAbort() => _abort?.Invoke();
    }
}
