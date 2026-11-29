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
using MushroomHollow.Gameplay.Enemies.Boss;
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
    /// T17 – co-op thật qua Photon Cloud: bản build Development (Builds/T16Dev) làm chủ phòng (Master Client, -mhHost),
    /// Editor là máy khách. Chỉ chạy khi gọi đích danh (cần Internet + bản build mới).
    /// </summary>
    public class CoopCloudPlayTests
    {
        private const string Exe = "Builds/T16Dev/MushroomHollow.exe";

        private System.Diagnostics.Process _host;

        [SetUp]
        public void NoAutoSingle() => NetSession.AutoSingle = false; // không tự chạy GameMode.Single xen giữa test co-op

        [TearDown]
        public void KillHost()
        {
            if (_host != null && !_host.HasExited) _host.Kill();
            _host = null;
        }

        private static IEnumerator Until(System.Func<bool> cond, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(cond(), "Hết thời gian chờ: " + what);
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_ClientFightsRoomWithMaster_EnemiesSyncedDamageRouted()
        {
            string exe = Path.GetFullPath(Exe);
            Assume.That(File.Exists(exe), "Chưa có bản build Development ở " + Exe);
            string codeFile = Path.GetFullPath("Builds/T16Dev/host_code.txt");
            if (File.Exists(codeFile)) File.Delete(codeFile);

            NetSession s = NetSession.Instance;
            Assert.IsNotNull(s);
            if (s.Runner != null) { Task l = s.Leave(); yield return Until(() => l.IsCompleted, 15f, "rời phòng cũ"); }

            // Editor vào làng (Hub), chọn Kiếm Sĩ.
            MetaProgress.SelectedClassId = "class.swordsman";
            SceneManager.LoadScene("Village");
            yield return Until(() => GameManager.Instance != null && GameManager.Instance.State == GameState.Hub && !GameManager.Instance.IsTransitioning, 20f, "vào làng");

            // Bản build làm chủ phòng.
            _host = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,
                $"-batchmode -nographics -logFile \"{Path.GetFullPath("Builds/T16Dev/host.log")}\" -mhHost -mhCodeFile \"{codeFile}\" -mhClass class.archer")
            { UseShellExecute = false });
            yield return Until(() => File.Exists(codeFile) && new FileInfo(codeFile).Length == RoomCode.Length, 45f, "chủ phòng tạo phòng");
            string code = File.ReadAllText(codeFile).Trim();

            Task<bool> join = s.JoinRoom(code);
            yield return Until(() => join.IsCompleted, 30f, "vào phòng " + code);
            Assert.IsTrue(join.Result, s.Message);
            Assert.IsFalse(s.IsMaster, "Editor là máy khách");
            yield return Until(() => s.Local != null, 10f, "LobbyPlayer của mình");
            s.ToggleReady();

            // Chủ phòng mở cổng → cả hai vào Tầng 1 cùng seed.
            yield return Until(() => SceneManager.GetActiveScene().name == "Dungeon" && NetScene.Floor != null && NetScene.Floor.Rooms.Count > 0, 40f, "vào hầm ngục theo chủ phòng");
            yield return Until(() => NetRoomState.Current != null && NetRoomState.Current.FloorKey == NetScene.CurrentKey, 20f, "ảnh chụp phòng của Master");
            Assert.IsFalse(NetCombat_IsAuthority(), "máy khách không mô phỏng quái");

            FloorManager floor = NetScene.Floor;
            Assert.IsTrue(floor.Rooms.Where(r => r.Spawner != null).All(r => r.Spawner.IsPuppet), "mọi phòng ở máy khách là con rối");

            // Thấy chủ phòng (bản sao Cung Thủ).
            NetPlayer hostPlayer = LobbyPlayer.All.Select(p => p.GetComponent<NetPlayer>()).First(p => !p.IsLocal);
            yield return Until(() => hostPlayer.Proxy != null, 15f, "bản sao của chủ phòng");
            Assert.IsTrue(hostPlayer.Proxy.IsProxy);

            // Mình đi vào phòng chiến đấu đầu tiên → Master bắt đầu trận (bản sao của mình vào phòng ở máy Master).
            Health me = CombatRegistry.LocalPlayer;
            Assert.IsNotNull(me);
            RoomInstance room = floor.Rooms.First(r => r.Spawner != null && r.Spawner.enabled && r.Node.Type == RoomType.Combat);
            me.GetComponent<PlayerController>().Teleport(room.transform.position);
            yield return Until(() => room.Spawner.State == RoomCombatState.Running, 20f, "Master bắt đầu trận trong phòng (cửa khóa ở máy khách)");
            yield return Until(() => NetRoomState.Current.ActiveSlots > 0 && CombatRegistry.Enemies.Any(e => e != null && !e.IsDead && e.GetComponent<EnemyBrain>()?.IsPuppet == true), 20f, "quái con rối xuất hiện");

            // Quái (AI ở Master) đánh trúng mình → Master gửi RPC → máu mình giảm.
            int startHp = me.Current;
            me.GetComponent<PlayerController>().Teleport(CombatRegistry.Enemies.First(e => e != null && !e.IsDead).transform.position + Vector3.right * 1.2f);
            yield return Until(() => me.Current < startHp || me.IsDead, 30f, "quái của Master đánh trúng nhân vật của máy khách");
            int hitHp = me.Current;
            Debug.Log($"[CoopCloud] Bị quái đánh: {startHp} → {hitHp}");

            // Mình hạ quái: sát thương gửi cho Master, Master hạ, ảnh chụp báo chết → phòng được dọn ở cả hai máy.
            me.ResetHealth();
            int kills = 0;
            float end = Time.realtimeSinceStartup + 90f;
            while (room.Spawner.State != RoomCombatState.Cleared && Time.realtimeSinceStartup < end)
            {
                foreach (Health e in CombatRegistry.Enemies.ToList())
                {
                    if (e == null || e.IsDead || !e.TryGetComponent(out EnemyBrain b) || !b.IsPuppet) continue;
                    var info = DamageInfo.Simple(9999f, Team.Player, me.gameObject);
                    info.Flags = DamageFlags.IgnoreInvulnerability;
                    DamageResult r = e.ApplyDamage(info);
                    Assert.IsFalse(r.Killed, "máy khách không được tự hạ quái (chỉ dự đoán)");
                    Assert.IsFalse(e.IsDead);
                    kills++;
                }
                if (me.Current < me.Max / 2) me.ResetHealth();
                yield return new WaitForSecondsRealtime(0.3f);
            }
            Assert.AreEqual(RoomCombatState.Cleared, room.Spawner.State, "phòng được dọn sạch theo Master");
            Assert.IsTrue(room.IsCleared);
            Assert.Greater(kills, 0);
            Debug.Log($"[CoopCloud] Phòng {room.name} dọn xong, đã gửi {kills} đòn hạ quái qua RPC.");

            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        private static bool NetCombat_IsAuthority() => NetGate.IsAuthority;

        /// <summary>Vào phòng co-op do bản build làm chủ, cùng xuống Tầng 1. Trả về khi đã có ảnh chụp phòng của Master.</summary>
        private IEnumerator JoinHostAndEnterDungeon(NetSession s, string hostArgs = "")
        {
            string exe = Path.GetFullPath(Exe);
            Assume.That(File.Exists(exe), "Chưa có bản build Development ở " + Exe);
            string codeFile = Path.GetFullPath("Builds/T16Dev/host_code.txt");
            if (File.Exists(codeFile)) File.Delete(codeFile);
            if (s.Runner != null) { Task l = s.Leave(); yield return Until(() => l.IsCompleted, 15f, "rời phòng cũ"); }

            MetaProgress.SelectedClassId = "class.swordsman";
            SceneManager.LoadScene("Village");
            yield return Until(() => GameManager.Instance != null && GameManager.Instance.State == GameState.Hub && !GameManager.Instance.IsTransitioning, 20f, "vào làng");
            _host = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,
                $"-batchmode -nographics -logFile \"{Path.GetFullPath("Builds/T16Dev/host.log")}\" -mhHost -mhCodeFile \"{codeFile}\" -mhClass class.archer {hostArgs}")
            { UseShellExecute = false });
            yield return Until(() => File.Exists(codeFile) && new FileInfo(codeFile).Length == RoomCode.Length, 45f, "chủ phòng tạo phòng");
            Task<bool> join = s.JoinRoom(File.ReadAllText(codeFile).Trim());
            yield return Until(() => join.IsCompleted, 30f, "vào phòng");
            Assert.IsTrue(join.Result, s.Message);
            yield return Until(() => s.Local != null, 10f, "LobbyPlayer của mình");
            s.ToggleReady();
            yield return Until(() => SceneManager.GetActiveScene().name == "Dungeon" && NetScene.Floor != null && NetScene.Floor.Rooms.Count > 0, 40f, "vào hầm ngục");
            yield return Until(() => NetRoomState.Current != null && NetRoomState.Current.FloorKey == NetScene.CurrentKey, 20f, "ảnh chụp phòng của Master");
        }

        private static NetPlayer HostPlayer() => LobbyPlayer.All.Select(p => p.GetComponent<NetPlayer>()).FirstOrDefault(p => p != null && !p.IsLocal);

        private sealed class HeldInput : IPlayerInputSource
        {
            public PlayerButtons Buttons;
            public PlayerInputData Current => new() { AimDirection = Vector2.up, Held = Buttons };
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_HostDowned_ClientHoldsE_RevivesHost()
        {
            NetSession s = NetSession.Instance;
            yield return JoinHostAndEnterDungeon(s, "-mhDownSelf");
            NetPlayer host = null;
            yield return Until(() => (host = HostPlayer()) != null && host.Proxy != null, 15f, "bản sao chủ phòng");
            yield return Until(() => host.LifeState == LifeState.Downed && host.Proxy.IsDead, 20f, "chủ phòng gục");

            Health me = CombatRegistry.LocalPlayer;
            var pc = me.GetComponent<PlayerController>();
            pc.Teleport(host.Proxy.transform.position + Vector3.right * 1f);
            if (me.TryGetComponent(out LocalInputProvider lip)) lip.enabled = false;
            var input = new HeldInput { Buttons = PlayerButtons.Interact };
            pc.SetInputSource(input);
            yield return Until(() => host.LifeState == LifeState.Alive, 10f, "giữ E 3 s cứu được chủ phòng");
            Assert.IsFalse(host.Proxy.IsDead);
            Assert.Less(host.Hp, host.MaxHp, "đứng dậy với 30% máu");
            Debug.Log($"[CoopCloud] Cứu chủ phòng: máu {host.Hp}/{host.MaxHp}");
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_EveryoneDown_TeamDefeated()
        {
            NetSession s = NetSession.Instance;
            yield return JoinHostAndEnterDungeon(s, "-mhDownSelf");
            NetPlayer host = null;
            yield return Until(() => (host = HostPlayer()) != null && host.LifeState == LifeState.Downed, 25f, "chủ phòng gục");
            Health me = CombatRegistry.LocalPlayer;
            var lethal = DamageInfo.Simple(99999f, Team.Neutral);
            lethal.Flags = DamageFlags.IgnoreInvulnerability | DamageFlags.IgnoreArmor;
            me.ApplyDamage(lethal);
            Assert.AreEqual(LifeState.Downed, me.GetComponent<CoopLife>().State, "co-op: hết máu là Gục");
            Assert.IsFalse(RunManager.Instance.HasEnded, "còn chờ cứu: chưa thua ngay");
            yield return Until(() => RunManager.Instance != null && RunManager.Instance.HasEnded, 10f, "cả đội không còn ai đứng → thua");
            Assert.IsFalse(RunManager.Instance.LastSummary.Victory);
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_SeesHostArrows_DoorVoteMovesWholeParty()
        {
            NetSession s = NetSession.Instance;
            yield return JoinHostAndEnterDungeon(s, "-mhBot");
            NetPlayer host = null;
            yield return Until(() => (host = HostPlayer()) != null && host.Proxy != null, 15f, "bản sao chủ phòng");

            // Chủ phòng (Cung Thủ bot) bắn liên tục: máy khách thấy mũi tên dựng lại (chỉ để nhìn).
            yield return Until(() => Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Any(p => p.isActiveAndEnabled && p.IsCosmetic), 15f, "thấy mũi tên của chủ phòng");

            // Luật cửa: mình đứng một mình ở cửa phòng mới 10 s → Master kéo cả đội sang.
            RoomManager rm = NetScene.Floor.RoomManager;
            RoomInstance start = rm.Current;
            DoorSocket door = start.Sockets.First(x => x.IsUsed && start.NeighborAt(x.Direction) != null && !start.NeighborAt(x.Direction).IsVisited);
            RoomInstance next = start.NeighborAt(door.Direction);
            Assert.IsTrue(door.Gate.activeSelf, "cửa sang phòng mới bị chặn khi chơi co-op");
            Health me = CombatRegistry.LocalPlayer;
            me.GetComponent<PlayerController>().Teleport(door.Doorway + (start.transform.position - door.Doorway).normalized * 1f);
            float t0 = Time.realtimeSinceStartup;
            yield return Until(() => rm.Current == next && next.Contains(me.transform.position), 20f, "Master kéo mình sang phòng mới");
            float waited = Time.realtimeSinceStartup - t0;
            Assert.GreaterOrEqual(waited, PartyVote.SoloSeconds - 1f, "một người phải đứng đủ 10 s");
            yield return Until(() => next.Contains(host.Proxy.transform.position), 10f, "chủ phòng cũng bị kéo sang");
            Debug.Log($"[CoopCloud] Luật cửa: cả đội sang {next.name} sau {waited:0.0} s");
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        /// <summary>
        /// Đầu ra T18: chơi trọn 1 run 2 người. Máy khách (Editor) đánh 3 boss – Vua Slime, Nhện Pha Lê, Trái Tim Mốc – theo phase của
        /// Master, đi qua cổng xuống tầng (luật cửa), và cả hai cùng thắng ở Tầng 3. Chủ phòng là bot đứng bắn ở phòng đầu.
        /// </summary>
        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_FullRun_ThreeFloorsThreeBosses_Victory()
        {
            NetSession s = NetSession.Instance;
            yield return JoinHostAndEnterDungeon(s, "-mhBot");
            Health me = CombatRegistry.LocalPlayer;
            var pc = me.GetComponent<PlayerController>();
            int cuesBefore = NetRoomState.BossCuesReceived;

            for (int floorNo = 1; floorNo <= 3; floorNo++)
            {
                FloorManager floor = NetScene.Floor;
                Assert.AreEqual(floorNo, floor.Floor);
                RoomInstance bossRoom = floor.Rooms.First(r => r.Node.Type == RoomType.Boss);
                var encounter = bossRoom.GetComponentInChildren<Gameplay.Enemies.Boss.BossEncounter>(true);
                IBossController boss = encounter.Boss;
                var puppet = boss.gameObject.GetComponent<Gameplay.Enemies.Boss.IPuppetBoss>();
                Assert.IsNotNull(puppet, boss.DisplayName + " đồng bộ được");
                Assert.IsTrue(puppet.IsPuppet, boss.DisplayName + " ở máy khách là con rối");

                me.ResetHealth();
                pc.Teleport(bossRoom.transform.position + Vector3.back * 4f);
                yield return Until(() => boss.IsActive && boss.gameObject.activeInHierarchy, 25f, boss.DisplayName + " xuất hiện theo Master");
                yield return Until(() => NetRoomState.Current.Boss.Active && boss.Health.Max == NetRoomState.Current.Boss.MaxHp, 10f, "máu " + boss.DisplayName + " theo ảnh chụp");
                yield return new WaitForSecondsRealtime(2f); // hết bất tử lúc xuất hiện, Master kịp ra vài chiêu

                // Đánh qua từng ngưỡng phase rồi hạ (Vua Slime: chỉ bị thương khi đã nhập lại).
                float[] thresholds = boss.PhaseThresholds;
                for (int ph = 0; ph < thresholds.Length; ph++)
                {
                    float targetHp = boss.Health.Max * (thresholds[ph] - 0.05f);
                    var hit = DamageInfo.Simple(Mathf.Max(1f, boss.Health.Current - targetHp), Team.Player, me.gameObject);
                    hit.Flags = DamageFlags.IgnoreArmor | DamageFlags.IgnoreInvulnerability;
                    boss.Health.ApplyDamage(hit);
                    int want = ph + 2;
                    yield return Until(() => boss.Phase >= want, 15f, $"{boss.DisplayName} sang phase {want} theo Master");
                    if (me.Current < me.Max / 2) me.ResetHealth();
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                var king = boss.gameObject.GetComponent<Gameplay.Enemies.Boss.SlimeKingBoss>();
                if (king != null) yield return Until(() => king.Merged, 25f, "Vua Slime nhập lại");
                var kill = DamageInfo.Simple(999999f, Team.Player, me.gameObject);
                kill.Flags = DamageFlags.IgnoreArmor | DamageFlags.IgnoreInvulnerability;
                float end = Time.realtimeSinceStartup + 20f;
                while (!boss.Health.IsDead && Time.realtimeSinceStartup < end)
                {
                    if (king == null || king.Merged) boss.Health.ApplyDamage(kill);
                    if (me.Current < me.Max / 2) me.ResetHealth();
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                Assert.IsTrue(boss.Health.IsDead, boss.DisplayName + " chết theo Master");
                yield return Until(() => bossRoom.IsCleared, 10f, "phòng boss " + floorNo + " dọn xong");
                Debug.Log($"[CoopCloud] Tầng {floorNo}: hạ {boss.DisplayName} (máu {boss.Health.Max}, cue nhận {NetRoomState.BossCuesReceived - cuesBefore})");

                // Dọn quái còn sót trong phòng boss (như người chơi thật) trước khi ra cổng.
                float sweepEnd = Time.realtimeSinceStartup + 10f;
                while (Time.realtimeSinceStartup < sweepEnd)
                {
                    var left = CombatRegistry.Enemies.Where(e => e != null && !e.IsDead && e.TryGetComponent(out EnemyBrain b) && bossRoom.Contains(e.transform.position)).ToList();
                    if (left.Count == 0) break;
                    foreach (Health e in left) e.ApplyDamage(kill);
                    yield return new WaitForSecondsRealtime(0.4f);
                }

                // Cổng: đứng 10 s → Master đưa cả đội xuống tầng / thắng ở tầng cuối.
                ExitPortal portal = bossRoom.GetComponentInChildren<ExitPortal>(false);
                Assert.IsNotNull(portal);
                me.ResetHealth();
                pc.Teleport(portal.transform.position + Vector3.right * 0.5f);
                if (floorNo < 3)
                {
                    int next = floorNo + 1;
                    yield return Until(() => NetScene.Floor != null && NetScene.Floor.Floor == next, 25f, $"cả đội xuống Tầng {next}");
                    yield return Until(() => NetRoomState.Current != null && NetRoomState.Current.FloorKey == NetScene.CurrentKey, 15f, $"Master cũng ở Tầng {next}");
                    me = CombatRegistry.LocalPlayer;
                    pc = me.GetComponent<PlayerController>();
                }
                else
                {
                    yield return new WaitForSecondsRealtime(1f);
                    NetPlayer mine = NetPlayer.All.FirstOrDefault(p => p.IsLocal);
                    Debug.Log($"[CoopCloud] Ở cổng cuối: phiếu cục bộ {PartyVote.Current}, phiếu mạng {mine?.Vote}, sống {!me.IsDead}, cổng {portal.isActiveAndEnabled}, khoảng cách {Vector3.Distance(me.transform.position, portal.transform.position):0.0}");
                    float until = Time.realtimeSinceStartup + 25f;
                    Vector3 stand = me.transform.position;
                    while (!(RunManager.Instance != null && RunManager.Instance.HasEnded) && Time.realtimeSinceStartup < until)
                    {
                        for (int k = 0; k < 8; k++)
                        {
                            yield return new WaitForSecondsRealtime(0.25f);
                            Vector3 drift = me.transform.position - stand;
                            if (drift.magnitude > 0.3f)
                            {
                                var hits = Physics.OverlapSphere(me.transform.position, 3f);
                                Debug.Log($"[CoopCloud] Bị dời {drift} (y {me.transform.position.y:0.00}) máu {me.Current} · đòn từ Master {NetCombat.RemoteHits}: {NetCombat.LastRemoteHit} · gần: {string.Join(", ", hits.Select(h => h.name).Distinct().Take(12))}");
                                stand = me.transform.position;
                            }
                        }
                        NetRoomState rs = NetRoomState.Current;
                        Debug.Log($"[CoopCloud] Master: lượt {rs?.RulesTicks}, phiếu {rs?.VoteInfo}, khóa {rs?.FloorKey}/{NetScene.CurrentKey}, phiếu mình {mine?.Vote}, sống {!me.IsDead}, life {me.GetComponent<CoopLife>().State}");
                    }
                    Assert.IsTrue(RunManager.Instance != null && RunManager.Instance.HasEnded, "thắng run sau Tầng 3");
                    Assert.IsTrue(RunManager.Instance.LastSummary.Victory, "cả đội phá đảo");
                }
            }
            Assert.Greater(NetRoomState.BossCuesReceived - cuesBefore, 0, "máy khách nhận cue chiêu boss để diễn lại");
            Debug.Log($"[CoopCloud] Trọn 1 run 2 người: thắng. Cue boss đã diễn lại: {NetRoomState.BossCuesReceived - cuesBefore}");
            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }

        [UnityTest, Explicit("Cần Internet + bản build Builds/T16Dev"), Category("Cloud")]
        public IEnumerator Cloud_ClientFightsSlimeKing_PhasesAndDeathFollowMaster()
        {
            NetSession s = NetSession.Instance;
            yield return JoinHostAndEnterDungeon(s);

            FloorManager floor = NetScene.Floor;
            RoomInstance bossRoom = floor.Rooms.First(r => r.Node.Type == RoomType.Boss);
            var encounter = bossRoom.GetComponentInChildren<Gameplay.Enemies.Boss.BossEncounter>(true);
            var king = encounter.Boss.gameObject.GetComponent<Gameplay.Enemies.Boss.SlimeKingBoss>();
            Assert.IsTrue(king.IsPuppet, "boss ở máy khách là con rối ngay từ lúc ghép tầng");
            bool defeated = false;
            void OnDefeated(Gameplay.Enemies.Boss.BossDefeated e) => defeated = true;
            EventBus.Subscribe<Gameplay.Enemies.Boss.BossDefeated>(OnDefeated);
            try
            {
                Health me = CombatRegistry.LocalPlayer;
                me.GetComponent<PlayerController>().Teleport(bossRoom.transform.position + Vector3.back * 3f);
                yield return Until(() => king.IsActive && king.gameObject.activeInHierarchy, 20f, "boss xuất hiện theo Master");
                yield return Until(() => NetRoomState.Current.Boss.Active && king.Health.Max == NetRoomState.Current.Boss.MaxHp, 10f, "máu boss theo ảnh chụp");
                yield return new WaitForSecondsRealtime(1.5f); // hết bất tử lúc xuất hiện ở Master

                // Đánh xuống còn ~25%: Master chuyển phase 2 → máy khách thấy boss tách 3.
                var big = DamageInfo.Simple(king.Health.Max * 0.75f, Team.Player, me.gameObject);
                big.Flags = DamageFlags.IgnoreArmor | DamageFlags.IgnoreInvulnerability;
                king.Health.ApplyDamage(big);
                Assert.IsFalse(king.Health.IsDead);
                yield return Until(() => king.Phase == 2 && king.Fragments.Count == 3, 15f, "boss tách 3 slime theo Master");
                Debug.Log($"[CoopCloud] Boss phase 2: máu {king.Health.Current}/{king.Health.Max}");

                // Chờ nhập lại (chỉ lúc đó mới bị thương) rồi hạ.
                yield return Until(() => king.Merged, 25f, "3 slime nhập lại theo Master");
                float end = Time.realtimeSinceStartup + 15f;
                var kill = DamageInfo.Simple(99999f, Team.Player, me.gameObject);
                kill.Flags = DamageFlags.IgnoreArmor | DamageFlags.IgnoreInvulnerability;
                while (!king.Health.IsDead && Time.realtimeSinceStartup < end)
                {
                    if (king.Merged) king.Health.ApplyDamage(kill);
                    if (me.Current < me.Max / 2) me.ResetHealth();
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                Assert.IsTrue(king.Health.IsDead, "boss chết theo Master");
                Assert.IsTrue(defeated, "máy khách nhận BossDefeated");
                yield return Until(() => bossRoom.IsCleared, 10f, "phòng boss được dọn (cổng xuống tầng hiện ra)");

                // T18: một người đứng ở cổng 10 s → Master đưa cả đội xuống Tầng 2 (cùng bản đồ, cùng ảnh chụp phòng).
                ExitPortal portal = bossRoom.GetComponentInChildren<ExitPortal>(false);
                Assert.IsNotNull(portal, "cổng xuống tầng hiện ra sau khi hạ boss");
                me.ResetHealth();
                me.GetComponent<PlayerController>().Teleport(portal.transform.position + Vector3.right * 0.5f);
                yield return Until(() => NetScene.Floor != null && NetScene.Floor.Floor == 2, 25f, "cả đội xuống Tầng 2 theo lệnh Master");
                yield return Until(() => NetRoomState.Current != null && NetRoomState.Current.FloorKey == NetScene.CurrentKey, 15f, "Master cũng ở Tầng 2 (ảnh chụp phòng mới)");
                Debug.Log("[CoopCloud] Cổng xuống tầng: cả đội sang Tầng 2.");
            }
            finally { EventBus.Unsubscribe<Gameplay.Enemies.Boss.BossDefeated>(OnDefeated); }

            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }
    }
}
