using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Hình nộm tập đánh cho Sandbox: không tấn công, hết máu thì đứng lại đầy máu sau
    /// <see cref="_respawnDelay"/> giây và quay về chỗ cũ (vì có thể bị đẩy lùi).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        [SerializeField] private float _respawnDelay = 1.5f;
        [SerializeField] private bool _returnToStart = true;

        private Health _health;
        private Vector3 _startPosition;
        private float _respawnAt = -1f;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _startPosition = transform.position;
        }

        private void OnEnable() => _health.Died += OnDied;
        private void OnDisable() => _health.Died -= OnDied;

        private void OnDied(Health _) => _respawnAt = Time.time + _respawnDelay;

        private void Update()
        {
            if (_respawnAt < 0f || Time.time < _respawnAt) return;
            _respawnAt = -1f;
            _health.ResetHealth();
            if (!_returnToStart) return;

            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = _startPosition;
            if (cc != null) cc.enabled = true;
            if (TryGetComponent(out Knockback kb)) kb.Clear();
        }
    }
}
