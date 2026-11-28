using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>
    /// CHỈ DÙNG TRONG SCENE THỬ (Sandbox): người chơi hết máu thì đứng dậy sau vài giây, kèm bất tử ngắn,
    /// để thử AI quái liên tục. Gục/cứu/hồn ma thật làm ở T18, chết kết thúc run ở T10.
    /// Gắn lên instance Player trong scene, KHÔNG gắn lên prefab.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class DebugAutoRevive : MonoBehaviour
    {
        [SerializeField] private float _delay = 3f;
        [SerializeField] private float _invulnerableAfter = 1.5f;

        private Health _health;
        private float _reviveAt = -1f;

        private void Awake() => _health = GetComponent<Health>();
        private void OnEnable() => _health.Died += OnDied;
        private void OnDisable() => _health.Died -= OnDied;

        private void OnDied(Health _) => _reviveAt = Time.time + _delay;

        private void Update()
        {
            if (_reviveAt < 0f || Time.time < _reviveAt) return;
            _reviveAt = -1f;
            if (!_health.IsDead) return; // đã được vật phẩm hồi sinh trước đó
            _health.ResetHealth();
            if (TryGetComponent(out Invulnerability inv)) inv.Grant(_invulnerableAfter);
        }
    }
}
