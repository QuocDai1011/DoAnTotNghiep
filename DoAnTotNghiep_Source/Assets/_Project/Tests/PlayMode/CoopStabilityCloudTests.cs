using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Run;
using MushroomHollow.Network;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>
    /// T19 – ổn định co-op qua Photon Cloud: Master thoát giữa trận, khách rớt mạng rồi vào lại đúng run, 4 người với độ trễ
    /// giả lập 150 ms (đo băng thông). Bản build Development (Builds/T16Dev) đóng vai chủ phòng / khách bot; Editor là một người chơi.
    /// Chỉ chạy khi gọi đích danh.
    /// </summary>
    public class CoopStabilityCloudTests
    {
        private const string Exe = "Builds/T16Dev/MushroomHollow.exe";
        private readonly List<System.Diagnostics.Process> _procs = new();

        [SetUp]
        public void NoAutoSingle() => NetSession.AutoSingle = false;

        [TearDown]
        public void KillProcesses()
        {
            foreach (var p in _procs) if (p != null && !p.HasExited) p.Kill();
            _procs.Clear();
            ResetConditions();
        }

        private static IEnumerator Until(System.Func<bool> cond, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(cond(), "Hết thời gian chờ: " + what);
        }

        private System.Diagnostics.Process Launch(string args, string log)
        {
            string exe = Path.GetFullPath(Exe);
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,
                $"-batchmode -nographics -logFile \"{Path.GetFullPath("Builds/T16Dev/" + log)}\" {args}") { UseShellExecute = false });
            _procs.Add(p);
            return p;
        }

        /// <summary>Giả lập độ trễ mỗi chiều cho kết nối Photon Cloud của Editor (bộ giả lập của Photon Realtime).</summary>
        private static void SetLatency(double oneWaySeconds) => NetSession.SimulatedLagMs = Mathf.RoundToInt((float)(oneWaySeconds * 1000.0));

        private static void ResetConditions() => SetLatency(0);

        /// <summary>Chủ phòng = bản build; Editor vào phòng, Sẵn sàng, cùng xuống Tầng 1. Trả về mã phòng qua <paramref name="code"/>.</summary>
        private IEnumerator HostAndJoin(NetSession s, string hostArgs, string[] code, System.Action<string> beforeEditorJoins = null)
        {
            string exe = Path.GetFullPath(Exe);
            Assume.That(File.Exists(exe), "Chưa có bản build Development ở " + Exe);
            string codeFile = Path.GetFullPath("Builds/T16Dev/host_code.txt");
            if (File.Exists(codeFile)) File.Delete(codeFile);
            if (s.Runner != null) { Task l = s.Leave(); yield return Until(() => l.IsCompleted, 15f, "rời phòng cũ"); }
            MetaProgress.UseStore(new MemoryMetaStore());
            MetaProgress.SelectedClassId = "class.swordsman";
            SceneManager.LoadScene("Village");
            yield return Until(() => GameManager.Instance != null && GameManager.Instance.State == GameState.Hub && !GameManager.Instance.IsTransitioning, 20f, "vào làng");
            Launch($"-mhHost -mhCodeFile \"{codeFile}\" -mhClass class.archer {hostArgs}", "host.log");
            yield return Until(() => File.Exists(codeFile) && new FileInfo(codeFile).Length == RoomCode.Length, 45f, "chủ phòng tạo phòng");
            code[0] = File.ReadAllText(codeFile).Trim();
            beforeEditorJoins?.Invoke(code[0]);
            Task<bool> join = s.JoinRoom(code[0]);
            yield return Until(() => join.IsCompleted, 30f, "vào phòng");
            Assert.IsTrue(join.Result, s.Message);
            yield return Until(() => s.Local != null, 10f, "LobbyPlayer của mình");
            s.ToggleReady();
            yield return Until(() => SceneManager.GetActiveScene().name == "Dungeon" && NetScene.Floor != null && NetScene.Floor.Rooms.Count > 0, 60f, "vào hầm ngục");
            yield return Until(() => NetRoomState.Current != null && NetRoomState.Current.FloorKey == NetScene.CurrentKey, 20f, "ảnh chụp phòng của Master");
        }

        private static IEnumerator ClearRoom(RoomInstance room, Health me, float seconds)
        {
            var kill = DamageInfo.Simple(99999f, Team.Player, me.gameObject);
            kill.Flags = DamageFlags.IgnoreInvulnerability | DamageFlags.IgnoreArmor;
            float end = Time.realtimeSinceStartup + seconds;
            while (room.Spawner.State != RoomCombatState.Cleared && Time.realtimeSinceStartup < end)
            {
                foreach (Health e in CombatRegistry.Enemies.ToList())
                    if (e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain _)) e.ApplyDamage(kill);
                if (me.IsDead || me.Current < me.Max / 2) me.ResetHealth();
                yield return new WaitForSecondsRealtime(0.3f);
            }
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_MasterLeavesMidFight_ClientTakesOverAndClearsRoom()
        {
            NetSession s = NetSession.Instance;
            var code = new string[1];
            yield return HostAndJoin(s, "", code);
            Assert.IsFalse(s.IsMaster);

            RoomInstance room = NetScene.Floor.Rooms.First(r => r.Spawner != null && r.Spawner.enabled && r.Node.Type == RoomType.Combat);
            Health me = CombatRegistry.LocalPlayer;
            me.GetComponent<PlayerController>().Teleport(room.transform.position);
            yield return Until(() => CombatRegistry.Enemies.Any(e => e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain b) && b.IsPuppet), 25f, "quái con rối xuất hiện");
            int puppets = CombatRegistry.Enemies.Count(e => e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain b) && b.IsPuppet);

            // Chủ phòng thoát đột ngột giữa trận.
            _procs[0].Kill();
            float t0 = Time.realtimeSinceStartup;
            yield return Until(() => s.Runner != null && s.Runner.IsSharedModeMasterClient && NetRoomState.Current != null && NetRoomState.Current.Object.HasStateAuthority, 60f, "máy này thành Master và giữ ảnh chụp phòng");
            float took = Time.realtimeSinceStartup - t0;
            yield return null;
            yield return null;
            Assert.IsTrue(NetGate.IsAuthority, "máy này giờ mô phỏng quái");
            Assert.IsFalse(CombatRegistry.Enemies.Any(e => e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain b) && b.IsPuppet), "con rối đã thành quái thật");
            Assert.IsFalse(room.Spawner.IsPuppet, "phòng chạy luật đợt ở máy này");
            Debug.Log($"[CoopStability] Master thoát → máy này tiếp quản sau {took:0.0} s ({puppets} con rối → quái thật)");

            yield return ClearRoom(room, me, 90f);
            Assert.AreEqual(RoomCombatState.Cleared, room.Spawner.State, "trận tiếp tục và dọn xong phòng sau khi đổi Master");
            Assert.IsFalse(RunManager.Instance.HasEnded, "run không bị kết thúc khi chủ phòng thoát");
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_GuestDisconnects_RunEndsAt60Percent_RejoinsSameFloorNextToTeam()
        {
            NetSession s = NetSession.Instance;
            var code = new string[1];
            yield return HostAndJoin(s, "", code);
            NetPlayer host = null;
            yield return Until(() => (host = NetPlayer.All.FirstOrDefault(p => !p.IsLocal)) != null && host.Proxy != null, 15f, "bản sao chủ phòng");

            // Rớt mạng (runner tắt đột ngột, không qua Rời phòng).
            _ = s.Runner.Shutdown();
            yield return Until(() => RunManager.Instance != null && RunManager.Instance.HasEnded, 15f, "run kết thúc khi rớt mạng");
            Assert.IsFalse(RunManager.Instance.LastSummary.Victory, "rớt mạng giữa run = như gục ngã (giữ 60% Bào Tử)");
            Assert.AreEqual(code[0], s.RejoinCode, "nhớ mã phòng để vào lại");
            StringAssert.Contains("60%", s.Message);

            RunManager.Instance.ReturnToVillage();
            yield return Until(() => GameManager.Instance.State == GameState.Hub && !GameManager.Instance.IsTransitioning, 25f, "về làng");

            // Vào lại bằng mã → xuống thẳng tầng hiện tại của nhóm, đứng cạnh đồng đội.
            Task<bool> rejoin = s.JoinRoom(s.RejoinCode);
            yield return Until(() => rejoin.IsCompleted, 30f, "vào lại phòng");
            Assert.IsTrue(rejoin.Result, s.Message);
            yield return Until(() => SceneManager.GetActiveScene().name == "Dungeon" && NetScene.Floor != null && NetScene.Floor.Rooms.Count > 0, 40f, "tự xuống hầm ngục theo nhóm");
            yield return Until(() => NetRoomState.Current != null && NetRoomState.Current.FloorKey == NetScene.CurrentKey, 20f, "cùng tầng với Master");
            Assert.AreEqual(NetRoomState.Current.FloorNo, NetScene.Floor.Floor);
            Assert.AreEqual(NetRoomState.Current.RunSeed, NetScene.Floor.Run.RunSeed, "cùng bản đồ (cùng seed)");
            yield return Until(() => !s.RejoinInProgress, 30f, "đặt nhân vật cạnh đồng đội");
            host = NetPlayer.All.FirstOrDefault(p => !p.IsLocal);
            Health me = CombatRegistry.LocalPlayer;
            Assert.IsNotNull(host?.Proxy);
            Assert.Less(Vector3.Distance(me.transform.position, host.Proxy.transform.position), 4f, "đứng cạnh chủ phòng");
            Debug.Log($"[CoopStability] Vào lại phòng {code[0]}: Tầng {NetScene.Floor.Floor}, cách chủ phòng {Vector3.Distance(me.transform.position, host.Proxy.transform.position):0.0} m");
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_FourPlayers_150msLatency_ScalingSyncAndBandwidth()
        {
            NetSession s = NetSession.Instance;
            var code = new string[1];
            SetLatency(0.075); // 75 ms mỗi chiều ≈ RTT thêm 150 ms (chỉ ở máy Editor)
            yield return HostAndJoin(s, "-mhPlayers 4 -mhBot", code, c =>
            {
                Launch($"-mhJoin {c} -mhReady -mhBot -mhClass class.mage", "join1.log");
                Launch($"-mhJoin {c} -mhReady -mhClass class.swordsman", "join2.log");
            });

            Assert.AreEqual(4, LobbyPlayer.All.Count, "4 người trong phòng");
            Assert.AreEqual(4, EnemyScaling.PartySize);
            yield return Until(() => NetPlayer.All.Count(p => !p.IsLocal && p.Proxy != null) == 3, 25f, "thấy 3 đồng đội");

            // Một phòng chiến đấu dưới độ trễ 150 ms: quái (×2,9 máu, +3 quái mỗi đợt) đồng bộ, sát thương qua RPC, dọn xong.
            NetStats.Reset();
            RoomInstance room = NetScene.Floor.Rooms.First(r => r.Spawner != null && r.Spawner.enabled && r.Node.Type == RoomType.Combat);
            Health me = CombatRegistry.LocalPlayer;
            me.GetComponent<PlayerController>().Teleport(room.transform.position);
            yield return Until(() => CombatRegistry.Enemies.Any(e => e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain b) && b.IsPuppet), 25f, "quái con rối");
            int maxAlive = 0;
            float fightStart = Time.realtimeSinceStartup;
            var kill = DamageInfo.Simple(99999f, Team.Player, me.gameObject);
            kill.Flags = DamageFlags.IgnoreInvulnerability | DamageFlags.IgnoreArmor;
            // Để quái đánh 6 s (đo băng thông lúc giao tranh) rồi mới hạ.
            float hold = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < hold)
            {
                maxAlive = Mathf.Max(maxAlive, NetRoomState.Current.ActiveSlots);
                if (me.IsDead || me.Current < me.Max / 2) me.ResetHealth();
                yield return new WaitForSecondsRealtime(0.25f);
            }
            float end = Time.realtimeSinceStartup + 90f;
            while (room.Spawner.State != RoomCombatState.Cleared && Time.realtimeSinceStartup < end)
            {
                maxAlive = Mathf.Max(maxAlive, NetRoomState.Current.ActiveSlots);
                foreach (Health e in CombatRegistry.Enemies.ToList())
                    if (e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain b) && b.IsPuppet) e.ApplyDamage(kill);
                if (me.IsDead || me.Current < me.Max / 2) me.ResetHealth();
                yield return new WaitForSecondsRealtime(0.3f);
            }
            Assert.AreEqual(RoomCombatState.Cleared, room.Spawner.State, "4 người + trễ 150 ms vẫn dọn xong phòng");
            float fight = Time.realtimeSinceStartup - fightStart;
            string stats = $"4 người, trễ giả lập 150 ms, giao tranh {fight:0} s, tối đa {maxAlive} quái cùng lúc: {NetStats.Summary()} · RTT Fusion {s.Runner.GetPlayerRtt(s.Runner.LocalPlayer) * 1000:0} ms";
            Debug.Log("[CoopStability] " + stats);
            Directory.CreateDirectory(Path.GetFullPath("Builds/T19"));
            File.AppendAllText(Path.GetFullPath("Builds/T19/net_stats.txt"), System.DateTime.Now.ToString("s") + " · " + stats + "\n");
            Assert.Greater(NetStats.Samples, 5, "có số đo băng thông");
            Assert.GreaterOrEqual(NetStats.AvgRtt, 150f, "RTT phản ánh độ trễ giả lập 150 ms");
            Assert.Greater(NetStats.AvgIn, 0f, "đo được lưu lượng nhận");

            // Boss Tầng 1 nhân máu theo 4 người (×2,9).
            RoomInstance bossRoom = NetScene.Floor.Rooms.First(r => r.Node.Type == RoomType.Boss);
            me.ResetHealth();
            me.GetComponent<PlayerController>().Teleport(bossRoom.transform.position + Vector3.back * 4f);
            yield return Until(() => NetRoomState.Current.Boss.Active, 25f, "boss xuất hiện");
            Assert.AreEqual(Mathf.RoundToInt(900 * 2.9f), NetRoomState.Current.Boss.MaxHp, "máu Vua Slime ×2,9 khi 4 người");
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }
    }
}
