using System.Collections.Generic;
using Fusion;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Avatar mạng của một người chơi (T17, Lộ trình 3.5). Máy chủ nhân vật (StateAuthority) chép vị trí, hướng, máu và
    /// cue hoạt ảnh của nhân vật cục bộ lên mạng; máy khác dựng một bản sao (proxy) có Health + Hurtbox để quái nhắm và đánh.
    /// Sát thương lên bản sao không trừ tại chỗ mà được Master gửi tới đây (<see cref="RPC_TakeDamage"/>).
    /// Nằm cùng NetworkObject với <see cref="LobbyPlayer"/>.
    /// </summary>
    public sealed class NetPlayer : NetworkBehaviour
    {
        private const float ProxyLerp = 14f;
        private const float ProxySnapDistance = 6f;

        private static readonly Dictionary<int, NetPlayer> s_byPlayer = new();
        private static readonly Dictionary<Health, NetPlayer> s_byProxy = new();

        [Networked] public Vector3 Position { get; set; }
        [Networked] public float Yaw { get; set; }
        [Networked] public int Hp { get; set; }
        [Networked] public int MaxHp { get; set; }
        [Networked] public NetworkBool Dead { get; set; }
        [Networked] public int SceneKey { get; set; }
        /// <summary>Trạng thái co-op (T18): Đứng / Gục / Hồn ma.</summary>
        [Networked] public byte Life { get; set; }
        /// <summary>Phiếu luật cửa (<see cref="PartyVote"/>): đang đứng ở cửa / cổng nào.</summary>
        [Networked] public int Vote { get; set; }

        /// <summary>Màu nhận diện theo người chơi (vòng dưới chân, mũi tên, ping, tên).</summary>
        public static Color ColorOf(int playerId) => (playerId % 4) switch
        {
            1 => new Color(0.35f, 0.85f, 1f),
            2 => new Color(1f, 0.6f, 0.25f),
            3 => new Color(0.55f, 1f, 0.45f),
            _ => new Color(1f, 0.45f, 0.8f),
        };

        public static IEnumerable<NetPlayer> All => s_byPlayer.Values;
        public LifeState LifeState => (LifeState)Life;
        public Color Color => ColorOf(PlayerId);
        public string ClassId => _lobby != null ? _lobby.ClassId.ToString() : string.Empty;

        private LobbyPlayer _lobby;
        private Health _boundLocal;
        private CharacterAnimator _boundAnimator;
        private GameObject _proxy;
        private Health _proxyHealth;
        private CharacterAnimator _proxyAnimator;
        private string _proxyClass;
        private CoopLife _boundLife;
        private GhostLook _proxyGhost;
        private bool _proxyGhostShown;
        private float _reviveHeld;
        private static MaterialPropertyBlock s_mpb; // tạo khi dùng: không được tạo trong khởi tạo tĩnh của MonoBehaviour

        public int PlayerId => Object != null ? Object.StateAuthority.PlayerId : -1;
        public bool IsLocal => Object != null && HasStateAuthority;
        public Health Proxy => _proxyHealth;

        public static NetPlayer Of(int playerId) => s_byPlayer.TryGetValue(playerId, out NetPlayer p) ? p : null;
        public static NetPlayer OwnerOfProxy(Health proxy) => proxy != null && s_byProxy.TryGetValue(proxy, out NetPlayer p) ? p : null;

        /// <summary>Nhân vật của người chơi <paramref name="playerId"/> trên máy này (nhân vật cục bộ hoặc bản sao).</summary>
        public static Health AvatarOf(int playerId)
        {
            NetPlayer p = Of(playerId);
            if (p == null) return null;
            return p.IsLocal ? CombatRegistry.LocalPlayer : p._proxyHealth;
        }

        /// <summary>PlayerId của chủ một nhân vật trên máy này (cục bộ hoặc bản sao), -1 nếu không phải người chơi.</summary>
        public static int PlayerIdOf(Health h)
        {
            if (h == null || h.Team != Team.Player) return -1;
            if (h.IsProxy) { NetPlayer o = OwnerOfProxy(h); return o != null ? o.PlayerId : -1; }
            foreach (NetPlayer p in s_byPlayer.Values) if (p.IsLocal) return p.PlayerId;
            return -1;
        }

        public override void Spawned()
        {
            _lobby = GetComponent<LobbyPlayer>();
            s_byPlayer[PlayerId] = this;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (s_byPlayer.TryGetValue(PlayerId, out NetPlayer p) && p == this) s_byPlayer.Remove(PlayerId);
            Unbind();
            DestroyProxy();
        }

        private void OnDestroy()
        {
            Unbind();
            DestroyProxy();
        }

        // ================= Máy chủ nhân vật =================

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            Health local = CombatRegistry.LocalPlayer;
            if (local != _boundLocal) Bind(local);
            SceneKey = NetScene.CurrentKey;
            Vote = PartyVote.Current;
            if (local == null) { Life = 0; return; }
            Life = _boundLife != null ? (byte)_boundLife.State : (byte)0;
            Position = local.transform.position;
            Yaw = local.transform.eulerAngles.y;
            Hp = local.Current;
            MaxHp = local.Max;
            Dead = local.IsDead;
        }

        private void Bind(Health local)
        {
            Unbind();
            _boundLocal = local;
            if (local == null) return;
            _boundAnimator = local.GetComponent<CharacterAnimator>();
            if (_boundAnimator != null) _boundAnimator.Cue += OnLocalCue;
            _boundLife = local.GetComponent<CoopLife>();
            if (_boundLife == null) _boundLife = local.gameObject.AddComponent<CoopLife>();
            Projectile.Launched += OnLocalProjectile;
        }

        private void Unbind()
        {
            if (_boundAnimator != null) _boundAnimator.Cue -= OnLocalCue;
            Projectile.Launched -= OnLocalProjectile;
            _boundAnimator = null;
            _boundLocal = null;
            _boundLife = null;
        }

        /// <summary>Đạn do nhân vật của tôi bắn: gửi "sự kiện bắn" cho máy khác dựng lại hình ảnh (không sát thương).</summary>
        private void OnLocalProjectile(Projectile p, Vector3 origin, Vector3 dir, Projectile.LaunchSettings settings)
        {
            if (_boundLocal == null || p == null || p.Damage.Source != _boundLocal.gameObject) return;
            if (Object == null || !Object.IsValid || !HasStateAuthority) return;
            GameDatabase db = GameDatabase.Instance;
            GameObject prefab = p.TryGetComponent(out PooledObject po) ? po.SourcePrefab : null;
            if (db == null || prefab == null) return;
            IReadOnlyList<GameObject> list = db.NetProjectiles;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == prefab) { RPC_Shot(i, origin, dir, settings.Speed, settings.Range, settings.Radius, settings.Scale); return; }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Unreliable)]
        public void RPC_Shot(int index, Vector3 origin, Vector3 dir, float speed, float range, float radius, float scale)
        {
            if (SceneKey != NetScene.CurrentKey) return;
            GameDatabase db = GameDatabase.Instance;
            if (db == null || index < 0 || index >= db.NetProjectiles.Count || db.NetProjectiles[index] == null) return;
            Projectile p = PoolService.Spawn(db.NetProjectiles[index], origin, Quaternion.LookRotation(dir)).GetComponent<Projectile>();
            if (p != null) p.LaunchCosmetic(origin, dir, new Projectile.LaunchSettings { Speed = speed, Range = range, Radius = radius, Scale = scale });
        }

        /// <summary>Đồng đội cứu tôi (giữ E 3 s cạnh bản sao đang gục của tôi).</summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Revive()
        {
            if (_boundLife != null && _boundLife.State == LifeState.Downed) _boundLife.Revive();
        }

        /// <summary>Ping (chuột giữa): mọi máy hiện dấu màu của tôi tại điểm này.</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_Ping(Vector3 point)
        {
            if (SceneKey != NetScene.CurrentKey) return;
            PingMarker.Show(point, Color);
        }

        public void Ping(Vector3 point)
        {
            if (Object != null && Object.IsValid && HasStateAuthority) RPC_Ping(point);
        }

        private void OnLocalCue(AnimCueKind kind, int arg, float duration)
        {
            if (Object != null && Object.IsValid && HasStateAuthority) RPC_Cue((byte)kind, arg, duration);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Unreliable)]
        public void RPC_Cue(byte kind, int arg, float duration)
        {
            if (_proxyAnimator != null) _proxyAnimator.ApplyCue((AnimCueKind)kind, arg, duration);
        }

        /// <summary>Master báo: quái <paramref name="enemySlot"/> đánh trúng nhân vật của tôi (-1 = boss / không rõ).</summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_TakeDamage(NetDamage damage, int enemySlot) => NetCombat.ApplyToLocalPlayer(damage, enemySlot);

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Status(byte type, float duration, float magnitude, int enemySlot) =>
            NetCombat.ApplyStatusToLocalPlayer((StatusType)type, duration, magnitude, enemySlot);

        // ================= Máy khác: bản sao =================

        public override void Render()
        {
            if (HasStateAuthority) return;
            bool sameScene = SceneKey != 0 && SceneKey == NetScene.CurrentKey && CombatRegistry.LocalPlayer != null;
            if (!sameScene) { DestroyProxy(); return; }
            string cls = _lobby != null ? _lobby.ClassId.ToString() : string.Empty;
            if (_proxy == null || cls != _proxyClass) CreateProxy(cls);
            if (_proxy == null) return;

            Transform t = _proxy.transform;
            Vector3 target = Position;
            if ((t.position - target).sqrMagnitude > ProxySnapDistance * ProxySnapDistance) t.position = target;
            else t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-ProxyLerp * Time.deltaTime));
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, Yaw, 0f), 1f - Mathf.Exp(-ProxyLerp * Time.deltaTime));

            if (Dead && !_proxyHealth.IsDead) _proxyHealth.NetworkKill(null);
            else if (!Dead && _proxyHealth.IsDead) _proxyHealth.ResetHealth();
            if (!Dead) _proxyHealth.SetNetworkHealth(Hp, MaxHp);

            bool ghost = LifeState == LifeState.Ghost;
            if (ghost != _proxyGhostShown)
            {
                _proxyGhostShown = ghost;
                GameDatabase db = GameDatabase.Instance;
                if (ghost) { _proxyGhost.Apply(db != null ? db.GhostMaterial : null); _proxyAnimator?.PlayGhost(); }
                else _proxyGhost.Clear();
            }
            UpdateRescue();
        }

        /// <summary>Máy tôi: đứng cạnh bản sao đang gục của người này và giữ E 3 s → gửi lệnh cứu cho chủ nhân vật.</summary>
        private void UpdateRescue()
        {
            Health me = CombatRegistry.LocalPlayer;
            if (LifeState != LifeState.Downed || me == null || me.IsDead || !me.TryGetComponent(out PlayerController pc)) { _reviveHeld = 0f; return; }
            Vector3 d = me.transform.position - _proxy.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 2f * 2f) { _reviveHeld = 0f; return; }
            if (pc.CurrentInput.IsHeld(PlayerButtons.Interact)) _reviveHeld += Time.deltaTime;
            else _reviveHeld = 0f;
            int pct = Mathf.Clamp(Mathf.RoundToInt(_reviveHeld / CoopLife.ReviveHoldTime * 100f), 0, 100);
            InteractPrompt.Request(_reviveHeld > 0f ? $"Đang cứu P{PlayerId}... {pct}%" : $"Giữ E {CoopLife.ReviveHoldTime:0} s để cứu P{PlayerId}", 40);
            if (_reviveHeld >= CoopLife.ReviveHoldTime)
            {
                _reviveHeld = 0f;
                RPC_Revive();
            }
        }

        private void CreateProxy(string classId)
        {
            DestroyProxy();
            GameDatabase db = GameDatabase.Instance;
            ClassDefinition cls = db != null && !string.IsNullOrEmpty(classId) ? db.Find<ClassDefinition>(classId) : null;
            if (cls == null && db != null && db.Classes.Count > 0) cls = db.Classes[0];

            var go = new GameObject($"Proxy_P{PlayerId}");
            go.SetActive(false);
            go.layer = PhysicsLayers.Player;
            go.transform.SetPositionAndRotation(Position, Quaternion.Euler(0f, Yaw, 0f));

            var health = go.AddComponent<Health>();
            health.Team = Team.Player;
            health.IsProxy = true;

            var hurt = new GameObject("Hurtbox") { layer = PhysicsLayers.PlayerHurtbox };
            hurt.transform.SetParent(go.transform, false);
            var capsule = hurt.AddComponent<CapsuleCollider>();
            capsule.radius = 0.45f;
            capsule.height = 1.8f;
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.isTrigger = true;
            hurt.AddComponent<Hurtbox>().SetHealth(health);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            if (cls != null && cls.ModelPrefab != null)
            {
                GameObject model = Instantiate(cls.ModelPrefab, visual.transform, false);
                model.name = "Model";
            }
            _proxyAnimator = go.AddComponent<CharacterAnimator>();
            _proxyGhost = go.AddComponent<GhostLook>();
            _proxyGhostShown = false;
            if (db != null && db.TeamRingMaterial != null)
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(ring.GetComponent<Collider>());
                ring.name = "TeamRing";
                ring.transform.SetParent(go.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                ring.transform.localScale = new Vector3(1.1f, 0.01f, 1.1f);
                var mr = ring.GetComponent<MeshRenderer>();
                mr.sharedMaterial = db.TeamRingMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                (s_mpb ??= new MaterialPropertyBlock()).SetColor("_BaseColor", Color);
                mr.SetPropertyBlock(s_mpb);
            }

            go.SetActive(true);
            health.SetNetworkHealth(Hp > 0 ? Hp : 1, MaxHp > 0 ? MaxHp : 100);
            _proxy = go;
            _proxyHealth = health;
            _proxyClass = classId;
            s_byProxy[health] = this;
        }

        private void DestroyProxy()
        {
            if (_proxyHealth != null) s_byProxy.Remove(_proxyHealth);
            if (_proxy != null) Destroy(_proxy);
            _proxy = null;
            _proxyHealth = null;
            _proxyAnimator = null;
            _proxyGhost = null;
            _proxyGhostShown = false;
            _proxyClass = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_byPlayer.Clear(); s_byProxy.Clear(); }
    }
}
