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
                yield return new WaitForSeconds(0.3f);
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
        private IEnumerator JoinHostAndEnterDungeon(NetSession s)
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
                $"-batchmode -nographics -logFile \"{Path.GetFullPath("Builds/T16Dev/host.log")}\" -mhHost -mhCodeFile \"{codeFile}\" -mhClass class.archer")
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
                yield return new WaitForSeconds(1.5f); // hết bất tử lúc xuất hiện ở Master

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
                    yield return new WaitForSeconds(0.3f);
                }
                Assert.IsTrue(king.Health.IsDead, "boss chết theo Master");
                Assert.IsTrue(defeated, "máy khách nhận BossDefeated");
                yield return Until(() => bossRoom.IsCleared, 10f, "phòng boss được dọn (cổng xuống tầng hiện ra)");
            }
            finally { EventBus.Unsubscribe<Gameplay.Enemies.Boss.BossDefeated>(OnDefeated); }

            Task leave = s.Leave();
            yield return Until(() => leave.IsCompleted, 15f, "rời phòng");
        }
    }
}
