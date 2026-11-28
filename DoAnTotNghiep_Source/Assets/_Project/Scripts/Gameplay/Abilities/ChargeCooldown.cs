using System;

namespace MushroomHollow.Gameplay.Abilities
{
    /// <summary>
    /// Hồi chiêu có nhiều lượt tích trữ (charge). Mặc định 1 lượt = hồi chiêu thường.
    /// Nâng cấp "+1 lần lướt né liên tiếp" của Thợ Rèn chỉ cần tăng <see cref="MaxCharges"/> (quyết định 3).
    /// Mỗi lượt hồi lại sau <see cref="Cooldown"/> giây, lần lượt từng lượt một.
    /// Lớp thuần, không phụ thuộc Unity, để dùng lại trong AbilitySystem (T7) và test được.
    /// </summary>
    public sealed class ChargeCooldown
    {
        private float _timer;

        public int MaxCharges { get; private set; }
        public int Charges { get; private set; }
        public float Cooldown { get; set; }

        public bool IsReady => Charges > 0;
        public bool IsFull => Charges >= MaxCharges;

        /// <summary>Tiến độ hồi lượt kế tiếp, 0..1 (1 khi đã đầy).</summary>
        public float Progress01 => IsFull ? 1f : Cooldown <= 0f ? 1f : Math.Clamp(_timer / Cooldown, 0f, 1f);

        /// <summary>Thời gian còn lại tới khi có thêm 1 lượt (0 khi đã đầy).</summary>
        public float RemainingTime => IsFull ? 0f : Math.Max(0f, Cooldown - _timer);

        public ChargeCooldown(float cooldown, int maxCharges = 1)
        {
            Cooldown = Math.Max(0f, cooldown);
            MaxCharges = Math.Max(1, maxCharges);
            Charges = MaxCharges;
        }

        public void Tick(float deltaTime)
        {
            if (IsFull) { _timer = 0f; return; }
            if (Cooldown <= 0f) { Charges = MaxCharges; _timer = 0f; return; }

            _timer += deltaTime;
            while (_timer >= Cooldown && Charges < MaxCharges)
            {
                _timer -= Cooldown;
                Charges++;
            }
            if (IsFull) _timer = 0f;
        }

        public bool TryConsume()
        {
            if (Charges <= 0) return false;
            Charges--;
            return true;
        }

        /// <summary>Đổi số lượt tối đa; lượt thêm vào được cấp ngay.</summary>
        public void SetMaxCharges(int maxCharges)
        {
            maxCharges = Math.Max(1, maxCharges);
            int added = maxCharges - MaxCharges;
            MaxCharges = maxCharges;
            Charges = Math.Clamp(Charges + Math.Max(0, added), 0, MaxCharges);
        }

        public void Refill()
        {
            Charges = MaxCharges;
            _timer = 0f;
        }
    }
}
