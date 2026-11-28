using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Giáp phía trước (Bọ Cánh Cứng: giảm 80% sát thương đến từ phía trước). Đòn từ sau lưng / hai bên nhận đủ,
    /// buộc người chơi đánh vòng ra sau (GDD mục 5, vai trò Tank). Sát thương theo thời gian (độc, cháy) không bị chặn.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class FrontArmor : MonoBehaviour, IDamageReducer
    {
        [SerializeField, Range(0f, 0.95f)] private float _reduction = 0.8f;
        [Tooltip("Góc vòng cung được che phía trước (độ).")]
        [SerializeField] private float _arc = 120f;

        private Health _health;

        public float Reduction => _reduction;

        private void Awake() => _health = GetComponent<Health>();
        private void OnEnable() => _health.AddReducer(this);
        private void OnDisable() => _health.RemoveReducer(this);

        public bool IsFrontal(in DamageInfo info)
        {
            Vector3 incoming = -info.Direction;
            incoming.y = 0f;
            if (incoming.sqrMagnitude < 0.0001f) return false;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            return Vector3.Angle(fwd, incoming) <= _arc * 0.5f;
        }

        public float GetReduction(in DamageInfo info)
        {
            if (info.Has(DamageFlags.NoHitReaction)) return 0f;
            return IsFrontal(info) ? _reduction : 0f;
        }
    }
}
