using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>Người chơi vừa dùng quả máu (mua ở cửa hàng hoặc túi mang theo). Nhiệm vụ "hạ boss không dùng quả máu" nghe sự kiện này.</summary>
    public readonly struct PotionUsed : IEvent
    {
        public readonly Health Player;
        public PotionUsed(Health player) => Player = player;
    }

    /// <summary>
    /// Túi quả máu mang theo từ làng (nâng cấp "Quả Máu Mang Theo" của Cô Bán Thuốc, GDD mục 7).
    /// Tự dùng khi máu xuống dưới <see cref="_threshold"/> (không cần thêm phím), hồi <see cref="_healPercent"/> máu tối đa.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class PotionPouch : MonoBehaviour
    {
        [SerializeField, Range(0.05f, 0.9f)] private float _threshold = 0.3f;
        [SerializeField, Range(0.05f, 1f)] private float _healPercent = 0.4f;

        private Health _health;

        public int Count { get; set; }
        public float Threshold => _threshold;

        private void Awake() => _health = GetComponent<Health>();

        private void OnEnable() => _health.Damaged += OnDamaged;
        private void OnDisable() => _health.Damaged -= OnDamaged;

        private void OnDamaged(Health h, in DamageInfo info, in DamageResult result)
        {
            if (Count <= 0 || h.IsDead || h.Normalized >= _threshold) return;
            Count--;
            h.Heal(Mathf.Max(1, Mathf.RoundToInt(h.Max * _healPercent)));
            EventBus.Publish(new FloatingText("Quả máu!", transform.position + Vector3.up * 2f, new Color(1f, 0.45f, 0.5f)));
            EventBus.Publish(new PotionUsed(h));
        }
    }
}
