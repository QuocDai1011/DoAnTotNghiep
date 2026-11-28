using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.UI.Feedback
{
    /// <summary>
    /// Lắng nghe <see cref="HealthDamaged"/> / <see cref="HealthHealed"/> trên EventBus và hiện số bay lên.
    /// Màu (GDD mục 10): trắng = thường, vàng = chí mạng, xanh lá = hồi máu; thêm đỏ = người chơi bị đánh.
    /// Nằm trên prefab dịch vụ PF_Core_Services nên có mặt ở mọi scene.
    /// </summary>
    public sealed class DamageNumberSpawner : MonoBehaviour
    {
        [SerializeField] private DamageNumber _prefab;
        [SerializeField] private int _prewarm = 24;
        [SerializeField] private float _heightOffset = 1.8f;

        [Header("Màu")]
        [SerializeField] private Color _normal = Color.white;
        [SerializeField] private Color _critical = new(1f, 0.85f, 0.15f);
        [SerializeField] private Color _heal = new(0.35f, 1f, 0.4f);
        [SerializeField] private Color _playerHurt = new(1f, 0.3f, 0.25f);

        [Header("Cỡ chữ")]
        [SerializeField] private float _normalScale = 1f;
        [SerializeField] private float _criticalScale = 1.45f;

        private bool _prewarmed;

        private void OnEnable()
        {
            EventBus.Subscribe<HealthDamaged>(OnDamaged);
            EventBus.Subscribe<HealthHealed>(OnHealed);
            EventBus.Subscribe<FloatingText>(OnText);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HealthDamaged>(OnDamaged);
            EventBus.Unsubscribe<HealthHealed>(OnHealed);
            EventBus.Unsubscribe<FloatingText>(OnText);
        }

        private void OnText(FloatingText e)
        {
            if (_prefab == null) return;
            if (!_prewarmed) { _prewarmed = true; PoolService.Prewarm(_prefab.gameObject, _prewarm); }
            Vector2 r = Random.insideUnitCircle * 0.35f;
            DamageNumber number = PoolService.Spawn(_prefab, e.Position + new Vector3(r.x, _heightOffset, r.y), Quaternion.identity);
            number.PlayText(e.Text, e.Color, _normalScale * 0.9f, new Vector3(r.x, 0f, r.y));
        }

        private void OnDamaged(HealthDamaged e)
        {
            if (e.Target != null && e.Result.Absorbed > 0 && e.Result.Amount <= 0)
            {
                OnText(new FloatingText("Khiên", e.Target.transform.position, new Color(0.6f, 0.85f, 1f)));
                return;
            }
            if (e.Result.Blocked || e.Result.Amount <= 0 || e.Target == null) return;
            bool playerHurt = e.Target.Team == Team.Player;
            Color color = playerHurt ? _playerHurt : e.Result.IsCritical ? _critical : _normal;
            float scale = e.Result.IsCritical ? _criticalScale : _normalScale;
            Spawn(e.Target.transform.position, e.Result.Amount, color, scale, false);
        }

        private void OnHealed(HealthHealed e)
        {
            if (e.Target == null) return;
            Spawn(e.Target.transform.position, e.Amount, _heal, _normalScale, true);
        }

        private void Spawn(Vector3 targetPosition, int amount, Color color, float scale, bool isHeal)
        {
            if (_prefab == null) return;
            if (!_prewarmed) { _prewarmed = true; PoolService.Prewarm(_prefab.gameObject, _prewarm); }

            // Lệch ngang ngẫu nhiên chỉ là hiệu ứng hình ảnh → được dùng UnityEngine.Random.
            Vector2 r = Random.insideUnitCircle * 0.35f;
            Vector3 pos = targetPosition + new Vector3(r.x, _heightOffset, r.y);
            Vector3 drift = new Vector3(r.x, 0f, r.y) * 1.5f;

            DamageNumber number = PoolService.Spawn(_prefab, pos, Quaternion.identity);
            number.Play(amount, color, scale, isHeal, drift);
        }
    }
}
