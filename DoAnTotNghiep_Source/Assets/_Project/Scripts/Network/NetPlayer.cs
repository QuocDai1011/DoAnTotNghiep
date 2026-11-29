using System.Collections.Generic;
using Fusion;
using MushroomHollow.Gameplay;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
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

        private LobbyPlayer _lobby;
        private Health _boundLocal;
        private CharacterAnimator _boundAnimator;
        private GameObject _proxy;
        private Health _proxyHealth;
        private CharacterAnimator _proxyAnimator;
        private string _proxyClass;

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
            if (local == null) return;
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
        }

        private void Unbind()
        {
            if (_boundAnimator != null) _boundAnimator.Cue -= OnLocalCue;
            _boundAnimator = null;
            _boundLocal = null;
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
            _proxyClass = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_byPlayer.Clear(); s_byProxy.Clear(); }
    }
}
