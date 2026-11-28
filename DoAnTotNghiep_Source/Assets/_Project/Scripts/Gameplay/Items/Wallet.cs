using System;
using MushroomHollow.Gameplay.Stats;
using UnityEngine;

namespace MushroomHollow.Gameplay.Items
{
    /// <summary>
    /// Hạt Vàng trong run (GDD mục 7): nhặt từ quái/rương, tiêu ở cửa hàng (T10), mất hết khi run kết thúc.
    /// Co-op: mỗi người một ví, tiền rơi ra được nhân bản cho từng người.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Wallet : MonoBehaviour
    {
        private PlayerStats _stats;
        private float _fraction; // phần lẻ khi có % thưởng vàng

        public int Gold { get; private set; }
        public event Action<Wallet, int> Changed;

        private void Awake() => _stats = GetComponent<PlayerStats>();

        /// <summary>Nhận vàng, đã nhân % thưởng (Túi Hạt Vàng). Trả về số thực nhận.</summary>
        public int AddGold(int amount)
        {
            if (amount <= 0) return 0;
            float total = amount * (_stats != null ? _stats.Sheet.GoldMultiplier : 1f) + _fraction;
            int whole = Mathf.FloorToInt(total);
            _fraction = total - whole;
            Gold += whole;
            Changed?.Invoke(this, whole);
            return whole;
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            Gold -= amount;
            Changed?.Invoke(this, -amount);
            return true;
        }

        public void ResetRun()
        {
            Gold = 0;
            _fraction = 0f;
            Changed?.Invoke(this, 0);
        }
    }
}
