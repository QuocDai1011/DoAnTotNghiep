using MushroomHollow.Gameplay.AI.BT;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T9: 8 loại nút Behavior Tree và Blackboard (thời gian truyền vào nên chạy được trong EditMode).</summary>
    public class BehaviorTreeTests
    {
        private static ActionNode Const(BtStatus s, string name = "a") => new(name, _ => s);

        private static BtStatus Run(BtNode root, float dt = 0.1f) => new BehaviorTree("test", root).Tick(dt);

        [Test]
        public void Selector_ReturnsFirstNonFailure()
        {
            Assert.AreEqual(BtStatus.Success, Run(new Selector("s", Const(BtStatus.Failure), Const(BtStatus.Success), Const(BtStatus.Running))));
            Assert.AreEqual(BtStatus.Running, Run(new Selector("s", Const(BtStatus.Failure), Const(BtStatus.Running))));
            Assert.AreEqual(BtStatus.Failure, Run(new Selector("s", Const(BtStatus.Failure), Const(BtStatus.Failure))));
        }

        [Test]
        public void Sequence_StopsAtFailure_RemembersRunningChild()
        {
            Assert.AreEqual(BtStatus.Failure, Run(new Sequence("q", Const(BtStatus.Success), Const(BtStatus.Failure), Const(BtStatus.Success))));
            int firstCalls = 0;
            var first = new ActionNode("first", _ => { firstCalls++; return BtStatus.Success; });
            var wait = new Wait("wait", 0.25f);
            var tree = new BehaviorTree("t", new Sequence("q", first, wait));
            Assert.AreEqual(BtStatus.Running, tree.Tick(0.1f));
            Assert.AreEqual(BtStatus.Running, tree.Tick(0.1f));
            Assert.AreEqual(BtStatus.Success, tree.Tick(0.1f));
            Assert.AreEqual(1, firstCalls, "Đang chờ thì không chạy lại con trước");
        }

        [Test]
        public void Parallel_AllOrAny()
        {
            Assert.AreEqual(BtStatus.Running, Run(new Parallel("p", false, Const(BtStatus.Success), Const(BtStatus.Running))));
            Assert.AreEqual(BtStatus.Success, Run(new Parallel("p", true, Const(BtStatus.Success), Const(BtStatus.Running))));
            Assert.AreEqual(BtStatus.Failure, Run(new Parallel("p", false, Const(BtStatus.Running), Const(BtStatus.Failure))));
            Assert.AreEqual(BtStatus.Success, Run(new Parallel("p", false, Const(BtStatus.Success), Const(BtStatus.Success))));
        }

        [Test]
        public void Inverter_FlipsResult()
        {
            Assert.AreEqual(BtStatus.Failure, Run(new Inverter("i", Const(BtStatus.Success))));
            Assert.AreEqual(BtStatus.Success, Run(new Inverter("i", Const(BtStatus.Failure))));
            Assert.AreEqual(BtStatus.Running, Run(new Inverter("i", Const(BtStatus.Running))));
        }

        [Test]
        public void Cooldown_BlocksUntilReady()
        {
            int calls = 0;
            var cd = new Cooldown("cd", 1f, new ActionNode("a", _ => { calls++; return BtStatus.Success; }));
            var tree = new BehaviorTree("t", cd);
            Assert.AreEqual(BtStatus.Success, tree.Tick(0.1f));
            Assert.AreEqual(BtStatus.Failure, tree.Tick(0.5f), "Đang hồi chiêu → Failure");
            Assert.AreEqual(BtStatus.Failure, tree.Tick(0.4f));
            Assert.AreEqual(BtStatus.Success, tree.Tick(0.2f), "Hết 1 s → chạy lại");
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void Cooldown_InitialDelay()
        {
            var tree = new BehaviorTree("t", new Cooldown("cd", 5f, Const(BtStatus.Success), initialDelay: 1f));
            Assert.AreEqual(BtStatus.Failure, tree.Tick(0.5f));
            Assert.AreEqual(BtStatus.Success, tree.Tick(0.6f));
        }

        [Test]
        public void Condition_And_Blackboard()
        {
            var tree = new BehaviorTree("t", new Condition("c", () => true));
            var bb = new Blackboard();
            bb.Set("phase", 2);
            Assert.AreEqual(2, bb.Get<int>("phase"));
            Assert.AreEqual(7, bb.Get("missing", 7));
            var cond = new Condition("phase==2", () => bb.Get<int>("phase") == 2);
            Assert.AreEqual(BtStatus.Success, Run(cond));
            bb.Set("phase", 1);
            Assert.AreEqual(BtStatus.Failure, Run(cond));
            Assert.AreEqual(BtStatus.Success, tree.Tick(0f));
        }

        [Test]
        public void Selector_HigherPriorityBranchAbortsRunningOne()
        {
            bool urgent = false, aborted = false;
            var low = new ActionNode("chase", _ => BtStatus.Running, abort: () => aborted = true);
            var tree = new BehaviorTree("t", new Selector("root",
                new Sequence("urgent", new Condition("urgent?", () => urgent), Const(BtStatus.Running, "phase change")),
                low));
            Assert.AreEqual(BtStatus.Running, tree.Tick(0.1f));
            Assert.AreEqual(BtStatus.Running, low.LastStatus);
            urgent = true;
            tree.Tick(0.1f);
            Assert.IsTrue(aborted, "Nhánh ưu tiên cao (đổi phase) phải ngắt nhánh đang chạy");
        }

        [Test]
        public void Nodes_RecordStatusForDebugger()
        {
            var a = Const(BtStatus.Failure, "a");
            var b = Const(BtStatus.Success, "b");
            var c = Const(BtStatus.Success, "c");
            var tree = new BehaviorTree("t", new Selector("root", a, b, c));
            tree.Tick(0.1f);
            Assert.AreEqual(BtStatus.Failure, a.LastStatus);
            Assert.AreEqual(BtStatus.Success, b.LastStatus);
            Assert.AreEqual(tree.TickCount, b.LastTick);
            Assert.AreNotEqual(tree.TickCount, c.LastTick, "c không được chạy ở lần tick này");
        }
    }
}
