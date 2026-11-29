using System.Collections.Generic;
using Fusion;
using MushroomHollow.Gameplay.Meta;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Một người chơi trong sảnh co-op (T16). Mỗi máy spawn một đối tượng cho mình (Shared Mode: máy đó giữ StateAuthority)
    /// và tự ghi lớp đã chọn + cờ Sẵn sàng; các máy khác chỉ đọc. Sống qua chuyển scene (DontDestroyOnLoad của runner).
    /// </summary>
    public sealed class LobbyPlayer : NetworkBehaviour
    {
        private static readonly List<LobbyPlayer> s_all = new();

        /// <summary>Mọi người chơi trong phòng, xếp theo PlayerId (thứ tự vào phòng).</summary>
        public static IReadOnlyList<LobbyPlayer> All => s_all;

        [Networked] public NetworkString<_32> ClassId { get; set; }
        [Networked] public NetworkBool Ready { get; set; }
        /// <summary>Máy này là Master Client (chủ phòng). Chủ phòng thoát thì Fusion chuyển quyền, cờ tự cập nhật.</summary>
        [Networked] public NetworkBool IsMaster { get; set; }

        public PlayerRef Owner => Object != null ? Object.StateAuthority : PlayerRef.None;
        public bool IsLocal => Object != null && HasStateAuthority;

        public static event System.Action ListChanged;

        public override void Spawned()
        {
            Runner.MakeDontDestroyOnLoad(gameObject);
            s_all.Add(this);
            s_all.Sort((a, b) => a.Owner.PlayerId.CompareTo(b.Owner.PlayerId));
            if (HasStateAuthority) PushLocalState();
            ListChanged?.Invoke();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            s_all.Remove(this);
            ListChanged?.Invoke();
        }

        private void OnDestroy()
        {
            if (s_all.Remove(this)) ListChanged?.Invoke();
        }

        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority) PushLocalState();
        }

        private void PushLocalState()
        {
            string cls = MetaProgress.SelectedClassId ?? string.Empty;
            if (ClassId.ToString() != cls) ClassId = cls;
            bool master = Runner.IsSharedModeMasterClient || Runner.GameMode == GameMode.Single;
            if (IsMaster != master) IsMaster = master;
        }

        /// <summary>Chủ phòng mở cổng: mọi máy (kể cả máy gửi) nhận seed chung rồi cùng vào hầm ngục.</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_StartRun(int seed)
        {
            if (NetSession.Instance != null) NetSession.Instance.OnRunStarted(seed);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_all.Clear(); ListChanged = null; }
    }
}
