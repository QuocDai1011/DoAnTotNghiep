using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Village;
using MushroomHollow.Network;
using MushroomHollow.UI.Menu;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>
    /// T16 – NetSession (NetBootstrap) chạy GameMode.Single: không cần Photon Cloud nên chạy được trong test tự động.
    /// Kết nối Shared thật (2 máy cùng mã phòng) kiểm tra tay, xem báo cáo T16.
    /// </summary>
    public class NetworkPlayTests
    {
        private static IEnumerator Wait(Task task, float timeout = 15f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!task.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(task.IsCompleted, "Hết thời gian chờ NetSession");
        }

        /// <summary>Đọc log của player đang chạy (file đang bị player giữ mở để ghi).</summary>
        private static string ReadShared(string path)
        {
            try
            {
                using var fs = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);
                using var r = new System.IO.StreamReader(fs);
                return r.ReadToEnd();
            }
            catch (System.IO.IOException) { return string.Empty; }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MetaProgress.UseStore(new MemoryMetaStore());
            NetSession.AutoSingle = false;
            Assert.IsNotNull(NetSession.Instance, "PF_Core_Services phải có NetSession (chạy menu Network/Build T16)");
            if (NetSession.Instance.Runner != null) yield return Wait(NetSession.Instance.Leave());
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (NetSession.Instance != null && NetSession.Instance.Runner != null) yield return Wait(NetSession.Instance.Leave());
        }

        [UnityTest]
        public IEnumerator Single_SpawnsLocalLobbyPlayer_ReadyToggles_LeaveCleansUp()
        {
            NetSession s = NetSession.Instance;
            MetaProgress.SelectedClassId = "class.archer";
            Task<bool> start = s.StartSingle();
            yield return Wait(start);
            Assert.IsTrue(start.Result, s.Message);
            Assert.AreEqual(NetStatus.InRoom, s.Status);
            Assert.IsTrue(s.IsMaster, "chơi đơn: máy mình là chủ");
            Assert.IsFalse(s.InParty, "Single không phải nhóm co-op – cổng hầm ngục đi đường chơi đơn");
            Assert.IsFalse(PartySession.Active);

            for (int i = 0; i < 10 && s.Local == null; i++) yield return null;
            LobbyPlayer me = s.Local;
            Assert.IsNotNull(me, "phải spawn LobbyPlayer cho người chơi");
            Assert.AreEqual(1, LobbyPlayer.All.Count);
            for (int i = 0; i < 10 && me.ClassId.ToString() != "class.archer"; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual("class.archer", me.ClassId.ToString(), "lớp đã chọn ở làng được ghi lên mạng");
            Assert.IsTrue((bool)me.IsMaster);

            Assert.IsFalse(s.AllReady);
            s.ToggleReady();
            Assert.IsTrue((bool)me.Ready);
            Assert.IsTrue(s.AllReady);
            Assert.AreEqual(1, s.ReadyCount(out int total));
            Assert.AreEqual(1, total);
            s.ToggleReady();
            Assert.IsFalse((bool)me.Ready);

            // RPC vào hầm ngục tới cả máy gửi; ngoài làng thì chỉ ghi nhận seed, không nạp scene.
            GameManager gm = GameManager.Instance;
            GameState prev = gm != null ? gm.State : GameState.Boot;
            if (gm != null) gm.MarkStateWithoutLoad(GameState.Run); // test trước có thể để lại Hub: không được nạp Dungeon thật
            s.ToggleReady();
            me.RPC_StartRun(4242);
            for (int i = 0; i < 10 && s.LastRunSeed != 4242; i++) yield return null;
            if (gm != null) gm.MarkStateWithoutLoad(prev);
            Assert.AreEqual(4242, s.LastRunSeed);
            Assert.IsFalse((bool)me.Ready, "nhận lệnh vào hầm ngục thì cờ Sẵn sàng tự tắt");
            Assert.AreEqual(0, RunLaunch.PendingSeed, "không ở làng thì không đặt seed cho run");

            yield return Wait(s.Leave());
            yield return null;
            Assert.AreEqual(NetStatus.Offline, s.Status);
            Assert.IsNull(s.Runner);
            Assert.AreEqual(0, LobbyPlayer.All.Count, "rời phòng thì xóa danh sách sảnh");
            Assert.IsNull(GameObject.Find("NetworkRunner"));
        }

        /// <summary>Cần mạng + App ID thật (docs/local/photon.txt): chỉ chạy khi gọi đích danh, không nằm trong bộ test thường.</summary>
        [UnityTest, Explicit("Cần Internet + Photon App ID"), Category("Cloud")]
        public IEnumerator Cloud_CreateRoom_ThenJoinUnknownCodeFails()
        {
            NetSession s = NetSession.Instance;
            Task<bool> create = s.CreateRoom();
            yield return Wait(create, 30f);
            Assert.IsTrue(create.Result, s.Message);
            Assert.IsTrue(s.InParty);
            Assert.IsTrue(s.IsMaster, "người tạo phòng là Master Client");
            Assert.IsTrue(RoomCode.IsValid(s.Code));
            Assert.AreEqual(s.Code, s.Runner.SessionInfo.Name, "mã phòng chính là SessionName");
            Assert.AreEqual("asia", s.Runner.SessionInfo.Region);
            for (int i = 0; i < 30 && s.Local == null; i++) yield return null;
            Assert.IsNotNull(s.Local);
            StringAssert.Contains("Chưa đủ", s.GatePrompt.Replace("Chờ mọi người", "Chưa đủ"));
            s.ToggleReady();
            Assert.IsTrue(s.CanEnter, "chủ phòng + mọi người sẵn sàng thì mở được cổng");
            yield return Wait(s.Leave(), 15f);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("StartGame Failed.*GameNotFound"));
            Task<bool> join = s.JoinRoom("ZZZZZZ");
            yield return Wait(join, 30f);
            Assert.IsFalse(join.Result, "vào phòng không tồn tại phải báo lỗi, không tự tạo phòng mới");
            Assert.AreEqual(NetStatus.Failed, s.Status);
            Debug.Log("[Cloud] " + s.Message);
        }

        /// <summary>
        /// "Hai máy vào cùng phòng bằng mã": Editor tạo phòng, mở bản build Development (Builds/T16Dev) với -mhJoin &lt;mã&gt; -mhReady.
        /// Kiểm tra sảnh thấy 2 người, người kia mang lớp Pháp Sư và đã Sẵn sàng, chủ phòng mở được cổng.
        /// </summary>
        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_SecondClientJoinsByCode_SeesClassAndReady()
        {
            string exe = System.IO.Path.GetFullPath("Builds/T16Dev/MushroomHollow.exe");
            Assume.That(System.IO.File.Exists(exe), "Chưa có bản build Development ở Builds/T16Dev");
            NetSession s = NetSession.Instance;
            MetaProgress.SelectedClassId = "class.swordsman";
            // Editor (chủ phòng) phải ở làng: nếu còn trong hầm ngục từ test trước, máy kia sẽ "vào lại giữa run" (T19) thay vì chờ lệnh mở cổng.
            UnityEngine.SceneManagement.SceneManager.LoadScene("Village");
            float until = Time.realtimeSinceStartup + 20f;
            while ((GameManager.Instance == null || GameManager.Instance.State != GameState.Hub || GameManager.Instance.IsTransitioning) && Time.realtimeSinceStartup < until) yield return null;
            Task<bool> create = s.CreateRoom();
            yield return Wait(create, 30f);
            Assert.IsTrue(create.Result, s.Message);

            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,
                $"-batchmode -nographics -logFile \"{System.IO.Path.GetFullPath("Builds/T16Dev/join.log")}\" -mhJoin {s.Code} -mhClass class.mage -mhReady")
            { UseShellExecute = false });
            try
            {
                float end = Time.realtimeSinceStartup + 60f;
                LobbyPlayer other = null;
                while (Time.realtimeSinceStartup < end)
                {
                    other = null;
                    foreach (LobbyPlayer lp in LobbyPlayer.All) if (lp != null && !lp.IsLocal) other = lp;
                    if (other != null && other.Ready) break;
                    yield return null;
                }
                Assert.IsNotNull(other, "máy thứ hai không vào được phòng " + s.Code);
                Assert.AreEqual(2, LobbyPlayer.All.Count);
                Assert.AreEqual("class.mage", other.ClassId.ToString());
                Assert.IsTrue((bool)other.Ready);
                Assert.IsFalse((bool)other.IsMaster, "người vào sau không phải chủ phòng");
                Assert.IsTrue(s.IsMaster);
                Assert.IsFalse(s.CanEnter, "chủ phòng chưa Sẵn sàng");
                s.ToggleReady();
                Assert.IsTrue(s.CanEnter);
                Debug.Log($"[Cloud] Phòng {s.Code}: 2 người, máy kia Pháp Sư + Sẵn sàng.");

                // Chủ phòng mở cổng: RPC tới mọi máy với seed chung; máy kia (đang ở làng) nạp Dungeon với đúng seed đó.
                s.RequestEnter();
                for (int i = 0; i < 10 && s.LastRunSeed == 0; i++) yield return null;
                int seed = s.LastRunSeed;
                Assert.AreNotEqual(0, seed, "RPC vào hầm ngục phải tới cả máy gửi");
                string log = System.IO.Path.GetFullPath("Builds/T16Dev/join.log");
                string needle = "run seed " + seed;
                end = Time.realtimeSinceStartup + 20f;
                bool got = false, dungeon = false;
                while (Time.realtimeSinceStartup < end && !(got && dungeon))
                {
                    string text = ReadShared(log);
                    got = text.Contains(needle);
                    dungeon = text.Contains("[FloorManager] Tầng 1 · run seed " + seed);
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                Assert.IsTrue(got, "máy kia không nhận lệnh mở cổng với seed " + seed);
                Assert.IsTrue(dungeon, "máy kia không vào Tầng 1 sau khi nhận lệnh");
                for (int i = 0; i < 30 && (bool)other.Ready; i++) yield return null;
                Assert.IsFalse((bool)other.Ready, "vào hầm ngục thì cờ Sẵn sàng tự tắt");
            }
            finally
            {
                if (p != null && !p.HasExited) p.Kill();
            }
        }

        [UnityTest]
        public IEnumerator JoinRoom_InvalidCode_FailsWithoutConnecting()
        {
            NetSession s = NetSession.Instance;
            Task<bool> join = s.JoinRoom("AB1");
            yield return Wait(join);
            Assert.IsFalse(join.Result);
            Assert.AreEqual(NetStatus.Failed, s.Status);
            Assert.IsNull(s.Runner);
            StringAssert.Contains("6 ký tự", s.Message);
        }

        [UnityTest]
        public IEnumerator RoomCodePanel_NormalizesValidCode_RejectsInvalid_BlocksGameplayInput()
        {
            RoomCodePanel panel = Object.FindAnyObjectByType<RoomCodePanel>();
            Assert.IsNotNull(panel, "PF_Core_Services phải có RoomCodePanel");
            string got = null;
            bool cancelled = false;
            EventBus.Publish(new RoomCodeRequested(c => got = c, () => cancelled = true));
            yield return null;
            Assert.IsTrue(panel.IsOpen);
            Assert.IsTrue(InputGate.GameplayBlocked, "gõ mã không được làm nhân vật chạy");

            panel.Submit("ab1");
            Assert.IsTrue(panel.IsOpen, "mã sai: giữ ô để gõ lại");
            Assert.IsNull(got);

            panel.Submit("abc 234");
            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual("ABC234", got);
            Assert.IsFalse(InputGate.GameplayBlocked);

            EventBus.Publish(new RoomCodeRequested(c => got = c, () => cancelled = true));
            yield return null;
            panel.Cancel();
            Assert.IsTrue(cancelled);
            Assert.IsFalse(InputGate.GameplayBlocked);
        }

        [UnityTest]
        public IEnumerator CommStone_Offline_OffersCreateAndJoin()
        {
            var go = new GameObject("CommStone");
            var stone = go.AddComponent<CommStone>();
            var titles = new List<string>();
            void OnChoice(ChoiceRequested e) { if (e.Owner == (object)stone) foreach (ChoiceOption o in e.Options) titles.Add(o.Title); }
            EventBus.Subscribe<ChoiceRequested>(OnChoice);
            try
            {
                stone.Open();
                yield return null;
                CollectionAssert.AreEqual(new[] { "Tạo phòng", "Vào phòng" }, titles);
            }
            finally
            {
                EventBus.Unsubscribe<ChoiceRequested>(OnChoice);
                EventBus.Publish(new ChoiceClosed(stone));
                Object.Destroy(go);
            }
        }

        [Test]
        public void DungeonGate_UsesPartyRules_WhenInParty()
        {
            var fake = new FakeParty { InParty = true, CanEnter = false, GatePrompt = "Chờ chủ phòng" };
            IPartySession old = PartySession.Current;
            PartySession.Current = fake;
            try
            {
                Assert.IsTrue(PartySession.Active);
                fake.InParty = false;
                Assert.IsFalse(PartySession.Active, "ra khỏi nhóm thì cổng về luật chơi đơn");
            }
            finally { PartySession.Current = old; }
        }

        private sealed class FakeParty : IPartySession
        {
            public bool InParty { get; set; }
            public string GatePrompt { get; set; }
            public bool CanEnter { get; set; }
            public int Requests;
            public void RequestEnter() => Requests++;
        }
    }
}
