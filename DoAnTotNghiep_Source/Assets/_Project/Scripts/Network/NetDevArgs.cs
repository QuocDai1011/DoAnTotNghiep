#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Chỉ có trong bản build Development: tham số dòng lệnh để thử co-op nhiều cửa sổ mà không phải bấm tay
    /// (dùng tiến trình trong bộ nhớ – không đụng khe lưu thật).
    /// <c>-mhJoin ABC234</c> vào phòng; <c>-mhHost -mhCodeFile đường_dẫn</c> tạo phòng, ghi mã ra file, tự Sẵn sàng và
    /// tự mở cổng hầm ngục khi có từ 2 người và mọi người đã Sẵn sàng; <c>-mhClass class.mage</c> chọn lớp;
    /// <c>-mhReady</c> bật Sẵn sàng sau khi vào; <c>-mhPlayers 4</c> chủ phòng chờ đủ 4 người mới mở cổng; trong hầm ngục: <c>-mhBot</c> đứng bắn liên tục về phía trước,
    /// <c>-mhDownSelf</c> tự gục 4 s sau khi vào (một lần). Test Cloud T16–T18 dùng.
    /// </summary>
    public sealed class NetDevArgs : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (Application.isEditor) return;
            string code = Arg("-mhJoin");
            bool host = Has("-mhHost");
            if (string.IsNullOrEmpty(code) && !host) return;
            NetSession.AutoSingle = false;
            var go = new GameObject("NetDevArgs");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<NetDevArgs>();
            string cls = Arg("-mhClass") ?? "class.mage";
            int players = int.TryParse(Arg("-mhPlayers"), out int n) ? Mathf.Clamp(n, 2, NetSession.MaxPlayers) : 2;
            runner.StartCoroutine(host ? Host(Arg("-mhCodeFile"), cls, players) : Join(code, cls, Has("-mhReady")));
            if (Has("-mhBot") || Has("-mhDownSelf")) runner.StartCoroutine(InDungeon(Has("-mhBot"), Has("-mhDownSelf")));
        }

        private static IEnumerator ToVillage(string cls)
        {
            MetaProgress.UseStore(new MemoryMetaStore());
            MetaProgress.SelectedClassId = cls;
            while (GameManager.Instance == null || NetSession.Instance == null) yield return null;
            GameManager gm = GameManager.Instance;
            while (gm.State == GameState.Boot || gm.IsTransitioning) yield return null;
            if (gm.State != GameState.Hub)
            {
                var menu = FindAnyObjectByType<MainMenuController>();
                if (menu != null) EventBus.Publish(new ChoiceClosed(menu));
                Debug.Log($"[NetDevArgs] {gm.State} → Hub: {gm.RequestState(GameState.Hub)}");
            }
            while (gm.State != GameState.Hub || gm.IsTransitioning) yield return null;
            Debug.Log($"[NetDevArgs] Đã ở làng (lớp {cls}).");
        }

        private static IEnumerator Join(string code, string cls, bool ready)
        {
            yield return ToVillage(cls);
            Task<bool> join = NetSession.Instance.JoinRoom(code);
            while (!join.IsCompleted) yield return null;
            Debug.Log($"[NetDevArgs] Join {code}: {join.Result} · {NetSession.Instance.Message}");
            if (!join.Result || !ready) yield break;
            while (NetSession.Instance.Local == null) yield return null;
            NetSession.Instance.ToggleReady();
        }

        private static IEnumerator Host(string codeFile, string cls, int players)
        {
            yield return ToVillage(cls);
            NetSession s = NetSession.Instance;
            Task<bool> create = s.CreateRoom();
            while (!create.IsCompleted) yield return null;
            Debug.Log($"[NetDevArgs] Tạo phòng: {create.Result} · {s.Code}");
            if (!create.Result) yield break;
            if (!string.IsNullOrEmpty(codeFile)) File.WriteAllText(codeFile, s.Code);
            while (s.Local == null) yield return null;
            s.ToggleReady();
            // Chờ đủ người + mọi người sẵn sàng rồi mở cổng như chủ phòng bấm E ở cổng.
            while (true)
            {
                s.ReadyCount(out int total);
                if (total >= players && s.CanEnter) break;
                yield return new WaitForSeconds(0.25f);
            }
            Debug.Log("[NetDevArgs] Đủ người sẵn sàng → mở cổng hầm ngục.");
            s.RequestEnter();
        }

        /// <summary>Input giả: giữ nút đánh, ngắm thẳng phía trước (bot bắn cung).</summary>
        private sealed class BotInput : IPlayerInputSource
        {
            public PlayerInputData Current => new() { AimDirection = Vector2.up, Held = PlayerButtons.Attack };
        }

        private static IEnumerator InDungeon(bool bot, bool downSelf)
        {
            while (NetScene.Floor == null || NetScene.Floor.Rooms.Count == 0 || CombatRegistry.LocalPlayer == null) yield return null;
            Health me = CombatRegistry.LocalPlayer;
            if (bot && me.TryGetComponent(out PlayerController pc))
            {
                if (me.TryGetComponent(out LocalInputProvider lip)) lip.enabled = false;
                pc.SetInputSource(new BotInput());
                Debug.Log("[NetDevArgs] Bot: giữ nút đánh.");
            }
            if (!downSelf) yield break;
            yield return new WaitForSeconds(4f);
            var info = DamageInfo.Simple(99999f, Team.Neutral);
            info.Flags = DamageFlags.IgnoreInvulnerability | DamageFlags.IgnoreArmor;
            me.ApplyDamage(info);
            Debug.Log($"[NetDevArgs] Tự gục: chết={me.IsDead}");
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        private static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
    }
}
#endif
