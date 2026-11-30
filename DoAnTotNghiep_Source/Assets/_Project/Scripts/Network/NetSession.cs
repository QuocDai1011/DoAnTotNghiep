using System;
using System.Threading.Tasks;
using Fusion;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Run;
using MushroomHollow.Gameplay.Village;
using UnityEngine;

namespace MushroomHollow.Network
{
    public enum NetStatus { Offline, Connecting, InRoom, Failed }

    /// <summary>
    /// NetBootstrap của T16: tạo/hủy NetworkRunner của Fusion 2. Chơi đơn = GameMode.Single, co-op = GameMode.Shared với
    /// SessionName là mã phòng 6 ký tự (region cố định "asia" trong PhotonAppSettings). Nằm trên PF_Core_Services (sống suốt game).
    /// Cài <see cref="IPartySession"/> để cổng hầm ngục biết luật của nhóm: chỉ chủ phòng mở, khi mọi người đã Sẵn sàng.
    /// </summary>
    public sealed class NetSession : MonoBehaviour, IPartySession
    {
        public const int MaxPlayers = 4;

        [SerializeField] private NetworkObject _lobbyPlayerPrefab;
        [Tooltip("Ảnh chụp phòng (T17) – Master Client object, Master sinh khi vào hầm ngục.")]
        [SerializeField] private NetworkObject _roomStatePrefab;

        private NetworkRunner _runner;
        private bool _busy;
        private NetCombat _combat;
        private int _lastPartySize = 1;

        /// <summary>
        /// Chơi đơn tự chạy qua GameMode.Single khi ở làng / hầm ngục (T17: một đường code cho chơi đơn và co-op).
        /// Test PlayMode tắt đi để không tạo NetworkRunner trong mọi test.
        /// </summary>
        public static bool AutoSingle { get; set; } = true;

        /// <summary>Lỗi tạo/vào phòng gần nhất (Đá Liên Lạc hiện lại), rỗng khi vào phòng thành công.</summary>
        public string LastError { get; private set; } = string.Empty;

        /// <summary>
        /// Giả lập độ trễ (ms, mỗi chiều) cho kết nối Photon Cloud của máy này – kiểm thử T19 "độ trễ 150 ms".
        /// Ở Shared Mode, Network Conditions của Fusion không tác động lên kết nối Cloud, nên dùng bộ giả lập của Photon Realtime.
        /// </summary>
        public static int SimulatedLagMs { get; set; }

        /// <summary>Mã phòng vừa rời / rớt mạng (T19): Đá Liên Lạc gợi ý "Vào lại phòng".</summary>
        public string RejoinCode { get; private set; } = string.Empty;

        /// <summary>Vừa vào lại giữa run: chờ dựng tầng rồi đặt nhân vật cạnh đồng đội.</summary>
        public bool RejoinInProgress => _teleportToTeam;

        private float _rejoinWatchUntil;
        private bool _teleportToTeam;
        private float _teleportGiveUpAt;
        private float _nextStatsAt;
        private Photon.Realtime.RealtimeClient _simClient;

        private static void ApplyLagSimulation(Photon.Realtime.RealtimeClient client)
        {
            var peer = client.LoadBalancingPeer;
            if (peer == null) return;
            peer.NetworkSimulationSettings.IncomingLag = SimulatedLagMs;
            peer.NetworkSimulationSettings.OutgoingLag = SimulatedLagMs;
            peer.IsSimulationEnabled = SimulatedLagMs > 0;
        }

        /// <summary>RTT (ms) do Photon peer đo – gồm cả độ trễ giả lập; -1 nếu không dùng client tự tạo.</summary>
        public int PeerRttMs => _simClient != null && _simClient.LoadBalancingPeer != null ? _simClient.LoadBalancingPeer.RoundTripTime : -1;

        public static NetSession Instance { get; private set; }

        public NetStatus Status { get; private set; } = NetStatus.Offline;
        /// <summary>Mã phòng đang ở (rỗng khi chơi đơn / chưa vào).</summary>
        public string Code { get; private set; } = string.Empty;
        /// <summary>Dòng trạng thái cho UI ("Đang kết nối...", lỗi).</summary>
        public string Message { get; private set; } = string.Empty;
        public NetworkRunner Runner => _runner;
        public bool IsShared => Status == NetStatus.InRoom && _runner != null && _runner.GameMode == GameMode.Shared;
        public bool IsMaster => _runner != null && _runner.IsRunning && (_runner.IsSharedModeMasterClient || _runner.GameMode == GameMode.Single);

        public event Action Changed;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            PartySession.Current = this;
            _combat = new NetCombat(this);
            NetGate.Current = _combat;
        }

        private void OnEnable() => EventBus.Subscribe<FloorBuilt>(OnFloorBuilt);
        private void OnDisable() => EventBus.Unsubscribe<FloorBuilt>(OnFloorBuilt);

        /// <summary>Tầng mới ghép xong: máy không phải Master đặt phòng/boss vào chế độ con rối ngay (trước khi ai bước vào phòng).</summary>
        private void OnFloorBuilt(FloorBuilt e)
        {
            if (_runner != null && _runner.IsRunning && _runner.GameMode == GameMode.Shared && !_runner.IsSharedModeMasterClient)
                NetRoomState.ApplyPuppetMode(e.Manager, true);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (ReferenceEquals(PartySession.Current, this)) PartySession.Current = null;
            if (ReferenceEquals(NetGate.Current, _combat)) NetGate.Current = null;
            if (_runner != null) _ = _runner.Shutdown();
        }

        private void Update()
        {
            // Độ khó theo số người (T18): Master đọc khi sinh quái / boss.
            int party = IsShared ? Mathf.Max(1, LobbyPlayer.All.Count) : 1;
            if (party != _lastPartySize) { _lastPartySize = party; Gameplay.Enemies.EnemyScaling.PartySize = party; }
            if (_busy) return;
            GameManager gm = GameManager.Instance;
            bool inWorld = gm != null && (gm.State == GameState.Hub || gm.State == GameState.Run || gm.State == GameState.Paused);
            if (Status != NetStatus.InRoom)
            {
                if (AutoSingle && inWorld && _runner == null) _ = StartSingle();
                return;
            }
            // Runner tự tắt (mất mạng, bị đá khỏi phòng): về trạng thái chơi đơn.
            if (_runner == null || !_runner.IsRunning)
            {
                bool wasShared = !string.IsNullOrEmpty(Code);
                if (wasShared) RejoinCode = Code;
                Cleanup();
                if (!wasShared) { SetStatus(NetStatus.Offline, string.Empty); return; }
                // T19 + quyết định 10: khách rớt mạng giữa run → run kết thúc như gục ngã (giữ 60% Bào Tử), vào lại bằng mã.
                RunManager run = RunManager.Instance;
                bool inRun = gm != null && (gm.State == GameState.Run || gm.State == GameState.Paused) && run != null && !run.HasEnded;
                if (inRun) run.End(victory: false);
                SetStatus(NetStatus.Failed, inRun
                    ? $"Mất kết nối với phòng {RejoinCode}: run kết thúc, giữ 60% Bào Tử. Vào lại ở Đá Liên Lạc."
                    : $"Mất kết nối với phòng {RejoinCode}.");
                LastError = Message;
                return;
            }
            // Về menu chính thì rời phòng.
            if (gm != null && gm.State == GameState.MainMenu) { _ = Leave(); return; }
            UpdateRoomState(gm);
            if (_runner.GameMode == GameMode.Shared)
            {
                UpdateRejoin(gm);
                if (Time.unscaledTime >= _nextStatsAt) { _nextStatsAt = Time.unscaledTime + 1f; NetStats.Sample(_simClient?.LoadBalancingPeer); }
            }
        }

        /// <summary>
        /// T19: vừa vào phòng mà nhóm đang ở hầm ngục (có ảnh chụp phòng của Master) → xuống thẳng tầng hiện tại cùng seed,
        /// rồi đặt nhân vật cạnh đồng đội.
        /// </summary>
        private void UpdateRejoin(GameManager gm)
        {
            float now = Time.unscaledTime;
            if (_rejoinWatchUntil > now && gm != null && gm.State == GameState.Hub && !gm.IsTransitioning)
            {
                NetRoomState rs = NetRoomState.Current;
                if (rs != null && rs.Object != null && rs.Object.IsValid && !rs.Object.HasStateAuthority && rs.RunSeed != 0 && rs.FloorNo > 0)
                {
                    _rejoinWatchUntil = 0f;
                    RunLaunch.PendingSeed = rs.RunSeed;
                    RunLaunch.PendingFloor = rs.FloorNo;
                    _teleportToTeam = true;
                    _teleportGiveUpAt = now + 30f;
                    SetStatus(NetStatus.InRoom, $"Nhóm đang ở Tầng {rs.FloorNo}: vào lại hầm ngục...");
                    Debug.Log($"[NetSession] Vào lại giữa run: seed {rs.RunSeed}, tầng {rs.FloorNo}");
                    DungeonGate.EnterDungeon();
                }
            }
            if (!_teleportToTeam) return;
            if (now > _teleportGiveUpAt) { _teleportToTeam = false; return; }
            Health me = CombatRegistry.LocalPlayer;
            if (me == null || NetScene.Floor == null || NetScene.Floor.Rooms.Count == 0) return;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.IsLocal || p.Proxy == null || p.SceneKey != NetScene.CurrentKey) continue;
                Vector3 target = p.Proxy.transform.position + p.Proxy.transform.right * 1.5f;
                if (me.TryGetComponent(out Gameplay.Player.PlayerController pc)) pc.Teleport(target);
                _teleportToTeam = false;
                Debug.Log($"[NetSession] Đã đặt nhân vật cạnh P{p.PlayerId}");
                break;
            }
        }

        /// <summary>Master: có ảnh chụp phòng khi đang ở hầm ngục, hủy khi rời hầm ngục.</summary>
        private void UpdateRoomState(GameManager gm)
        {
            if (_roomStatePrefab == null || !IsMaster) return;
            // Giữ tới khi rời scene hầm ngục (kể cả màn tổng kết): hủy sớm làm mất RPC cuối (thắng / thua cả đội) ở máy khác.
            bool inDungeon = NetScene.Floor != null;
            NetRoomState current = NetRoomState.Current;
            if (inDungeon && current == null)
                _runner.Spawn(_roomStatePrefab, flags: NetworkSpawnFlags.SharedModeStateAuthMasterClient | NetworkSpawnFlags.DontDestroyOnLoad);
            else if (!inDungeon && current != null && current.Object != null && current.Object.HasStateAuthority)
                _runner.Despawn(current.Object);
        }

        // ---------- Tạo / vào / rời ----------

        public Task<bool> CreateRoom() => Begin(GameMode.Shared, RoomCode.Generate(new System.Random()), create: true);

        public Task<bool> JoinRoom(string code)
        {
            code = RoomCode.Normalize(code);
            if (!RoomCode.IsValid(code)) { SetStatus(NetStatus.Failed, $"Mã phòng phải gồm {RoomCode.Length} ký tự (chữ và số)."); return Task.FromResult(false); }
            return Begin(GameMode.Shared, code, create: false);
        }

        /// <summary>Chơi đơn qua cùng đường code (GameMode.Single, không cần mạng). Test PlayMode dùng để chạy sảnh không cần Photon Cloud.</summary>
        public Task<bool> StartSingle() => Begin(GameMode.Single, "solo", create: true);

        public async Task Leave()
        {
            if (_runner == null) { SetStatus(NetStatus.Offline, Message); return; }
            _busy = true;
            NetworkRunner r = _runner;
            _runner = null;
            try { await r.Shutdown(); }
            catch (Exception e) { Debug.LogWarning("[NetSession] Shutdown: " + e.Message); }
            bool wasShared = r.GameMode == GameMode.Shared;
            if (wasShared) RejoinCode = Code;
            Cleanup(r);
            _busy = false;
            SetStatus(NetStatus.Offline, wasShared ? "Đã rời phòng." : Message);
        }

        private async Task<bool> Begin(GameMode mode, string session, bool create)
        {
            if (_busy) return false;
            if (_runner != null) await Leave();
            _busy = true;
            bool shared = mode == GameMode.Shared;
            if (shared) SetStatus(NetStatus.Connecting, create ? "Đang tạo phòng..." : $"Đang vào phòng {session}...");

            var go = new GameObject("NetworkRunner");
            DontDestroyOnLoad(go);
            _runner = go.AddComponent<NetworkRunner>();
            _runner.ProvideInput = false; // nhân vật do chính máy chủ của nó điều khiển (owner), không gửi input lên mạng
            INetworkSceneManager scenes = go.AddComponent<NetworkSceneManagerDefault>();

            StartGameResult result;
            try
            {
                var args = new StartGameArgs
                {
                    GameMode = mode,
                    SessionName = session,
                    PlayerCount = MaxPlayers,
                    SceneManager = scenes,
                    EnableClientSessionCreation = create, // "Vào phòng" không được tự tạo phòng mới khi gõ sai mã
                };
                _simClient = null;
                if (shared)
                {
                    // Tự tạo client Photon để đo lưu lượng (BytesIn/Out) và giả lập độ trễ khi kiểm thử (T19).
                    var client = new Photon.Realtime.RealtimeClient(Photon.Client.ConnectionProtocol.Udp);
                    if (SimulatedLagMs > 0)
                    {
                        ApplyLagSimulation(client);
                        Debug.Log($"[NetSession] Giả lập độ trễ {SimulatedLagMs} ms mỗi chiều");
                    }
                    args.RealtimeClient = client;
                    _simClient = client;
                }
                result = await _runner.StartGame(args);
            }
            catch (Exception e)
            {
                result = null;
                Debug.LogWarning("[NetSession] StartGame: " + e.Message);
            }

            if (result == null || !result.Ok || _runner == null || !_runner.IsRunning)
            {
                string why = result == null ? "lỗi không rõ" : Explain(result.ShutdownReason, result.ErrorMessage);
                if (_runner != null) { try { await _runner.Shutdown(); } catch { /* đã tắt */ } }
                Cleanup();
                _busy = false;
                if (shared)
                {
                    SetStatus(NetStatus.Failed, (create ? "Không tạo được phòng: " : "Không vào được phòng: ") + why);
                    LastError = Message;
                }
                else
                {
                    AutoSingle = false; // không thử lại liên tục
                    SetStatus(NetStatus.Offline, Message);
                    Debug.LogWarning("[NetSession] Không chạy được GameMode.Single: " + why);
                }
                return false;
            }

            Code = mode == GameMode.Shared ? session : string.Empty;
            if (_simClient != null && SimulatedLagMs > 0) ApplyLagSimulation(_simClient); // bật lại sau khi đã vào Game Server (lúc đổi server cờ bị đặt lại)
            if (_lobbyPlayerPrefab != null) _runner.Spawn(_lobbyPlayerPrefab, inputAuthority: _runner.LocalPlayer);
            else Debug.LogWarning("[NetSession] Chưa gán prefab LobbyPlayer (chạy menu Mushroom Hollow/Network/Build T16).");
            _busy = false;
            if (shared)
            {
                LastError = string.Empty;
                RejoinCode = string.Empty;
                _rejoinWatchUntil = Time.unscaledTime + 10f; // nhóm đang trong hầm ngục thì vào lại run (T19)
                NetStats.Reset();
            }
            SetStatus(NetStatus.InRoom, shared ? $"Đã vào phòng {session}." : Message);
            return true;
        }

        private static string Explain(ShutdownReason reason, string error) => reason switch
        {
            ShutdownReason.GameNotFound => "không có phòng nào mang mã này.",
            ShutdownReason.GameIsFull => $"phòng đã đủ {MaxPlayers} người.",
            ShutdownReason.GameClosed => "phòng đã đóng.",
            ShutdownReason.PhotonCloudTimeout or ShutdownReason.ConnectionTimeout => "hết thời gian kết nối (kiểm tra mạng).",
            ShutdownReason.InvalidAuthentication or ShutdownReason.CustomAuthenticationFailed => "App ID Photon không hợp lệ.",
            _ => string.IsNullOrEmpty(error) ? reason.ToString() : error,
        };

        private void Cleanup(NetworkRunner r = null)
        {
            r ??= _runner;
            _runner = null;
            Code = string.Empty;
            if (r != null) Destroy(r.gameObject);
        }

        private void SetStatus(NetStatus status, string message)
        {
            Status = status;
            Message = message ?? string.Empty;
            Changed?.Invoke();
        }

        // ---------- Sảnh ----------

        public LobbyPlayer Local
        {
            get
            {
                foreach (LobbyPlayer p in LobbyPlayer.All) if (p != null && p.IsLocal) return p;
                return null;
            }
        }

        public int ReadyCount(out int total)
        {
            int ready = 0;
            total = 0;
            foreach (LobbyPlayer p in LobbyPlayer.All)
            {
                if (p == null || p.Object == null) continue;
                total++;
                if (p.Ready) ready++;
            }
            return ready;
        }

        public bool AllReady => ReadyCount(out int total) == total && total > 0;

        /// <summary>Bật/tắt Sẵn sàng của mình (phím R trong sảnh).</summary>
        public void ToggleReady()
        {
            LobbyPlayer me = Local;
            if (me != null) me.Ready = !me.Ready;
        }

        // ---------- IPartySession (cổng hầm ngục) ----------

        public bool InParty => IsShared;

        public bool CanEnter => IsShared && IsMaster && AllReady;

        public string GatePrompt
        {
            get
            {
                int ready = ReadyCount(out int total);
                if (!IsMaster) return $"Chờ chủ phòng mở cổng · sẵn sàng {ready}/{total}";
                return AllReady ? "Bấm E: dẫn cả nhóm xuống hầm ngục" : $"Chờ mọi người sẵn sàng ({ready}/{total}) · R: sẵn sàng";
            }
        }

        public void RequestEnter()
        {
            LobbyPlayer me = Local;
            if (!CanEnter || me == null) return;
            int seed = new System.Random().Next(1, int.MaxValue);
            me.RPC_StartRun(seed);
        }

        /// <summary>Nhận lệnh vào hầm ngục của chủ phòng (mọi máy). T16: mỗi máy chạy run với cùng seed; đồng bộ nhân vật/quái ở T17.</summary>
        internal void OnRunStarted(int seed)
        {
            LobbyPlayer me = Local;
            if (me != null) me.Ready = false;
            LastRunSeed = seed;
            GameManager gm = GameManager.Instance;
            bool inHub = gm == null || gm.State == GameState.Hub;
            Debug.Log($"[NetSession] Chủ phòng mở cổng · run seed {seed}{(inHub ? string.Empty : $" (bỏ qua: đang ở {gm.State})")}");
            if (!inHub) return;
            RunLaunch.PendingSeed = seed;
            DungeonGate.EnterDungeon();
        }

        /// <summary>Seed của lần vào hầm ngục gần nhất (test kiểm tra mọi máy nhận cùng seed).</summary>
        public int LastRunSeed { get; private set; }
    }
}
