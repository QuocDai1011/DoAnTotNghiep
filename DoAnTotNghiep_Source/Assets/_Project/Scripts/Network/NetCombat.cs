using Fusion;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Cài đặt <see cref="INetGate"/> (T17, Lộ trình 3.5): định tuyến sát thương và hiệu ứng giữa các máy.
    /// - Quái chỉ mô phỏng ở Master: người chơi khác đánh quái → dự đoán tại chỗ + RPC tới Master (<see cref="NetRoomState"/>).
    /// - Máu người chơi do chính máy người đó giữ: quái (ở Master) đánh trúng bản sao → RPC tới chủ nhân vật (<see cref="NetPlayer"/>).
    /// - Ở máy không phải Master, đòn của quái lên nhân vật cục bộ bị chặn (Master sẽ gửi tới nếu thật sự trúng).
    /// </summary>
    public sealed class NetCombat : INetGate
    {
        private static bool s_applyingRemote;
        private readonly NetSession _session;

        public NetCombat(NetSession session) => _session = session;

        /// <summary>Chẩn đoán: số đòn Master báo trúng nhân vật của máy này và đòn gần nhất.</summary>
        public static int RemoteHits { get; private set; }
        public static string LastRemoteHit { get; private set; } = "";

        public bool IsAuthority
        {
            get
            {
                NetworkRunner r = _session != null ? _session.Runner : null;
                return r == null || !r.IsRunning || r.GameMode == GameMode.Single || r.IsSharedModeMasterClient;
            }
        }

        private static bool FromEnemy(in DamageInfo info) => info.SourceTeam == Team.Enemy;

        public bool InterceptDamage(Health target, in DamageInfo info, out DamageResult result)
        {
            result = default;
            if (s_applyingRemote || target == null) return false;
            NetworkRunner runner = _session != null ? _session.Runner : null;
            if (runner == null || !runner.IsRunning || runner.GameMode == GameMode.Single) return false;
            bool authority = runner.IsSharedModeMasterClient;

            if (target.Team == Team.Enemy)
            {
                if (authority) return false;
                NetRoomState room = NetRoomState.Current;
                if (room != null && room.ForwardDamage(target, info))
                {
                    result = target.ApplyPredicted(info); // hiện số sát thương, nháy, hút máu... ngay; Master quyết định máu thật
                    return true;
                }
                result = new DamageResult { Blocked = true, RemainingHealth = target.Current };
                return true;
            }

            if (target.Team == Team.Player)
            {
                if (target.IsProxy)
                {
                    NetPlayer owner = NetPlayer.OwnerOfProxy(target);
                    if (authority && FromEnemy(info) && owner != null && owner.Object != null && owner.Object.IsValid && !target.IsDead)
                    {
                        owner.RPC_TakeDamage(NetDamage.From(info), NetRoomState.SlotOfSource(info.Source));
                        result = new DamageResult { Amount = Mathf.Max(1, Mathf.RoundToInt(info.BaseDamage)), RemainingHealth = target.Current };
                        return true;
                    }
                    result = new DamageResult { Blocked = true, RemainingHealth = target.Current };
                    return true;
                }
                if (!authority && FromEnemy(info))
                {
                    result = new DamageResult { Blocked = true, RemainingHealth = target.Current };
                    return true;
                }
            }
            return false;
        }

        public bool InterceptStatus(StatusEffectHandler target, StatusType type, float duration, GameObject source, float magnitude)
        {
            if (s_applyingRemote || target == null) return false;
            NetworkRunner runner = _session != null ? _session.Runner : null;
            if (runner == null || !runner.IsRunning || runner.GameMode == GameMode.Single) return false;
            bool authority = runner.IsSharedModeMasterClient;
            if (!target.TryGetComponent(out Health h)) return false;
            bool sourceIsEnemy = source != null && source.TryGetComponent(out Health sh) && sh.Team == Team.Enemy;

            if (h.Team == Team.Enemy)
            {
                if (authority) return false;
                NetRoomState room = NetRoomState.Current;
                if (room != null) room.ForwardStatus(h, type, duration, magnitude);
                return true;
            }
            if (h.IsProxy)
            {
                NetPlayer owner = NetPlayer.OwnerOfProxy(h);
                if (authority && sourceIsEnemy && owner != null && owner.Object != null && owner.Object.IsValid)
                    owner.RPC_Status((byte)type, duration, magnitude, NetRoomState.SlotOfSource(source));
                return true;
            }
            return !authority && sourceIsEnemy;
        }

        // ---------- Nhận từ mạng ----------

        /// <summary>Chủ nhân vật nhận đòn của quái do Master gửi: áp như bị đánh trúng tại chỗ (bất tử, khiên, giáp vẫn tính).</summary>
        internal static void ApplyToLocalPlayer(NetDamage damage, int enemySlot)
        {
            Health local = CombatRegistry.LocalPlayer;
            if (local == null) return;
            GameObject source = NetRoomState.SourceOfSlot(enemySlot);
            RemoteHits++;
            LastRemoteHit = $"ô {enemySlot} ({(source != null ? source.name : "?")}) {damage.BaseDamage:0} st, bật lùi {damage.Knockback:0.0}";
            DamageInfo info = damage.ToInfo(source);
            s_applyingRemote = true;
            try
            {
                DamageResult r = local.ApplyDamage(info);
                if (!r.Blocked && !info.Has(DamageFlags.NoHitReaction) && info.Knockback > 0f && local.TryGetComponent(out Knockback kb))
                    kb.Apply(info.Direction, info.Knockback);
            }
            finally { s_applyingRemote = false; }
        }

        internal static void ApplyStatusToLocalPlayer(StatusType type, float duration, float magnitude, int enemySlot)
        {
            Health local = CombatRegistry.LocalPlayer;
            if (local == null || !local.TryGetComponent(out StatusEffectHandler st)) return;
            s_applyingRemote = true;
            try { st.Apply(type, duration, NetRoomState.SourceOfSlot(enemySlot), magnitude); }
            finally { s_applyingRemote = false; }
        }

        /// <summary>Master áp sát thương người chơi khác gửi tới (nguồn = bản sao của người đó để tính aggro / người hạ gục).</summary>
        internal static DamageResult ApplyFromRemotePlayer(Health target, in DamageInfo info)
        {
            s_applyingRemote = true;
            try
            {
                DamageResult r = target.ApplyDamage(info);
                if (!r.Blocked && !info.Has(DamageFlags.NoHitReaction) && info.Knockback > 0f && target.TryGetComponent(out Knockback kb))
                    kb.Apply(info.Direction, info.Knockback);
                return r;
            }
            finally { s_applyingRemote = false; }
        }

        internal static void ApplyStatusFromRemotePlayer(StatusEffectHandler target, StatusType type, float duration, GameObject source, float magnitude)
        {
            s_applyingRemote = true;
            try { target.Apply(type, duration, source, magnitude); }
            finally { s_applyingRemote = false; }
        }
    }
}
