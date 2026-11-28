using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Pha lê rơi từ trần (Nhện Pha Lê phase 2): vòng đỏ lớn dần trong <see cref="Delay"/> giây,
    /// 0,3 s cuối khối pha lê rơi xuống, chạm đất gây sát thương vùng cho người chơi rồi vỡ vụn.
    /// </summary>
    public sealed class FallingCrystal : MonoBehaviour, IPoolable
    {
        [SerializeField] private Transform _crystal;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private GameObject _shatterVfx;
        [SerializeField] private float _fallHeight = 9f;
        [SerializeField] private float _fallTime = 0.3f;
        [SerializeField] private float _linger = 0.5f;

        private GroundTelegraph _telegraph;
        private DamageInfo _damage;
        private float _timer, _delay, _radius;
        private bool _active, _landed;

        public bool IsActive => _active;

        public void Launch(Vector3 ground, float delay, float radius, in DamageInfo damage)
        {
            transform.position = ground;
            _delay = Mathf.Max(_fallTime + 0.05f, delay);
            _radius = radius;
            _damage = damage;
            _timer = 0f;
            _active = true;
            _landed = false;
            _telegraph = GroundTelegraph.Spawn(_telegraphPrefab, ground, radius);
            if (_crystal != null) { _crystal.gameObject.SetActive(false); _crystal.localScale = Vector3.one; }
        }

        private void Update()
        {
            if (!_active) return;
            _timer += Time.deltaTime;
            if (!_landed)
            {
                float t = Mathf.Clamp01(_timer / _delay);
                if (_telegraph != null) _telegraph.Show(transform.position, _radius, t);
                float fallStart = _delay - _fallTime;
                if (_crystal != null && _timer >= fallStart)
                {
                    _crystal.gameObject.SetActive(true);
                    float f = Mathf.Clamp01((_timer - fallStart) / _fallTime);
                    _crystal.localPosition = Vector3.up * (_fallHeight * (1f - f * f));
                }
                if (_timer >= _delay) Land();
                return;
            }
            float k = Mathf.Clamp01((_timer - _delay) / _linger);
            if (_crystal != null) _crystal.localScale = Vector3.one * Mathf.Max(0.01f, 1f - k);
            if (k >= 1f) { _active = false; PoolService.Release(gameObject); }
        }

        private void Land()
        {
            _landed = true;
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
            if (_crystal != null) _crystal.localPosition = Vector3.zero;
            CameraShake.Shake(0.3f);
            if (_shatterVfx != null) PooledVfx.Play(_shatterVfx, transform.position + Vector3.up * 0.3f);
            AreaDamage.Apply(transform.position, _radius, _damage, PhysicsLayers.PlayerHurtboxMask);
        }

        /// <summary>Hủy (boss chết giữa chừng).</summary>
        public void Cancel()
        {
            if (!_active) return;
            _active = false;
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
            PoolService.Release(gameObject);
        }

        void IPoolable.OnSpawned() { _active = false; }
        void IPoolable.OnDespawned()
        {
            _active = false;
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
        }
    }
}
