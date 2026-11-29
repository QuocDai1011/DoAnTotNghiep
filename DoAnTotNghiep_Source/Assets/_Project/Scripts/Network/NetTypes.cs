using Fusion;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// <see cref="DamageInfo"/> gói gọn để gửi qua RPC (T17). Nguồn (GameObject) không gửi được: bên nhận tự đặt
    /// theo người gửi (bản sao nhân vật) hoặc theo ô quái.
    /// </summary>
    public struct NetDamage : INetworkStruct
    {
        public float BaseDamage;
        public float BonusPercent;
        public float CritMultiplier;
        public float Knockback;
        public Vector3 Direction;
        public Vector3 HitPoint;
        public byte Type;
        public byte Flags;
        public byte Team;
        public NetworkBool IsCritical;

        public static NetDamage From(in DamageInfo d) => new()
        {
            BaseDamage = d.BaseDamage,
            BonusPercent = d.BonusPercent,
            CritMultiplier = d.CritMultiplier,
            Knockback = d.Knockback,
            Direction = d.Direction,
            HitPoint = d.HitPoint,
            Type = (byte)d.Type,
            Flags = (byte)d.Flags,
            Team = (byte)d.SourceTeam,
            IsCritical = d.IsCritical,
        };

        public DamageInfo ToInfo(GameObject source) => new()
        {
            Source = source,
            SourceTeam = (Team)Team,
            BaseDamage = BaseDamage,
            BonusPercent = BonusPercent,
            CritMultiplier = CritMultiplier,
            Knockback = Knockback,
            Direction = Direction,
            HitPoint = HitPoint,
            Type = (DamageType)Type,
            Flags = (DamageFlags)Flags,
            IsCritical = IsCritical,
        };
    }

    /// <summary>Một ô trong ảnh chụp phòng: trạng thái một con quái do Master gửi.</summary>
    public struct EnemySnap : INetworkStruct
    {
        public const byte FlagDead = 1, FlagStunned = 2;

        /// <summary>Loại quái (chỉ số trong <see cref="EnemyKinds"/> + 1). 0 = ô trống.</summary>
        public byte Kind;
        /// <summary>Thế hệ của ô: đổi khi ô được dùng cho con quái khác.</summary>
        public byte Gen;
        public byte Flags;
        /// <summary>Thuộc tính tinh anh + 1 (0 = quái thường).</summary>
        public byte Elite;
        /// <summary>PlayerId của mục tiêu đòn đánh gần nhất / của người hạ gục (khi chết).</summary>
        public byte Target;
        public byte Killer;
        /// <summary>Tăng mỗi lần quái bắt đầu ra đòn: máy khác diễn lại đòn đó.</summary>
        public ushort AttackSerial;
        public int Hp;
        public int MaxHp;
        public Vector3 Position;
        public float Yaw;

        public readonly bool Dead => (Flags & FlagDead) != 0;
    }

    /// <summary>Boss của tầng (Vua Slime ở Tầng 1) trong ảnh chụp phòng.</summary>
    public struct BossSnap : INetworkStruct
    {
        public NetworkBool Active;
        public NetworkBool Dead;
        public NetworkBool Merged;
        public byte Phase;
        public byte Killer;
        public int Hp;
        public int MaxHp;
        public Vector3 Position;
        public float Yaw;
        public Vector3 Fragment0;
        public Vector3 Fragment1;
        public Vector3 Fragment2;

        public readonly Vector3 Fragment(int i) => i == 0 ? Fragment0 : i == 1 ? Fragment1 : Fragment2;
    }
}
