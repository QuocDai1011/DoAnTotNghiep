using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>Phát lên EventBus mỗi khi một Health mất máu (Health.Damaged là bản cục bộ). HUD, âm thanh, số sát thương chỉ lắng nghe sự kiện này.</summary>
    public readonly struct HealthDamaged : IEvent
    {
        public readonly Health Target;
        public readonly DamageInfo Info;
        public readonly DamageResult Result;

        public HealthDamaged(Health target, in DamageInfo info, in DamageResult result)
        {
            Target = target;
            Info = info;
            Result = result;
        }
    }

    public readonly struct HealthDied : IEvent
    {
        public readonly Health Target;
        public readonly GameObject Killer;

        public HealthDied(Health target, GameObject killer)
        {
            Target = target;
            Killer = killer;
        }
    }

    /// <summary>Chữ bay lên trên đầu ("Miễn", "Đỡ!"...). UI hiển thị bằng cùng pool với số sát thương.</summary>
    public readonly struct FloatingText : IEvent
    {
        public readonly string Text;
        public readonly Vector3 Position;
        public readonly Color Color;

        public FloatingText(string text, Vector3 position, Color color)
        {
            Text = text;
            Position = position;
            Color = color;
        }
    }

    public readonly struct HealthHealed : IEvent
    {
        public readonly Health Target;
        public readonly int Amount;

        public HealthHealed(Health target, int amount)
        {
            Target = target;
            Amount = amount;
        }
    }

    /// <summary>Số hiệu layer (khớp ProjectSettings/TagManager). Dùng thay vì gọi LayerMask.NameToLayer mỗi lần.</summary>
    public static class PhysicsLayers
    {
        public const int Player = 6;
        public const int Enemy = 7;
        public const int PlayerHurtbox = 8;
        public const int EnemyHurtbox = 9;
        public const int PlayerHitbox = 10;
        public const int EnemyHitbox = 11;
        public const int Environment = 12;

        public const int PlayerHurtboxMask = 1 << PlayerHurtbox;
        public const int EnemyHurtboxMask = 1 << EnemyHurtbox;
        public const int EnvironmentMask = 1 << Environment | 1 << 0; // Environment + Default
    }

    /// <summary>
    /// Bộ sinh số ngẫu nhiên cho chiến đấu (chí mạng, proc vật phẩm). Từ T5 sẽ được RunContext
    /// gieo lại bằng seed của run; hiện tại gieo theo thời gian khi vào Play Mode.
    /// </summary>
    public static class CombatRandom
    {
        public static SeededRandom Rng { get; private set; } = new(System.Environment.TickCount);

        public static void Reseed(int seed) => Rng = new SeededRandom(seed);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode() => Rng = new SeededRandom(System.Environment.TickCount);
    }
}
