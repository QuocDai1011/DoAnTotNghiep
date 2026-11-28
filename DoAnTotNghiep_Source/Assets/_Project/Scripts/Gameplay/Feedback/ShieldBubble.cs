using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Bong bóng pha lê bao quanh quái đang có khiên hấp thụ (<see cref="Health.Shield"/>).
    /// Lấy từ pool, bám theo mục tiêu, mờ dần theo lượng khiên còn lại, tự trả về pool khi khiên vỡ/hết hạn.
    /// </summary>
    public sealed class ShieldBubble : MonoBehaviour, IPoolable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer _renderer;
        [SerializeField] private Color _color = new(0.55f, 0.8f, 1f, 0.35f);
        [SerializeField] private float _height = 0.7f;
        [SerializeField] private float _radius = 1.1f;

        private Health _target;
        private int _startShield;
        private float _age;
        private MaterialPropertyBlock _block;

        public Health Target => _target;

        public static ShieldBubble Attach(ShieldBubble prefab, Health target, float radius)
        {
            if (prefab == null || target == null) return null;
            ShieldBubble b = PoolService.Spawn(prefab, target.transform.position, Quaternion.identity);
            b._target = target;
            b._startShield = Mathf.Max(1, target.Shield);
            b._radius = radius;
            b._age = 0f;
            b.LateUpdate();
            return b;
        }

        private void LateUpdate()
        {
            if (_target == null || !_target.isActiveAndEnabled || _target.IsDead || _target.Shield <= 0)
            {
                PoolService.Release(gameObject);
                return;
            }
            _age += Time.deltaTime;
            float pop = Mathf.Min(1f, _age / 0.2f); // phồng ra khi vừa nhận khiên
            float pulse = 1f + 0.04f * Mathf.Sin(_age * 6f);
            transform.position = _target.transform.position + Vector3.up * _height;
            transform.localScale = Vector3.one * (_radius * 2f * pop * pulse);
            if (_renderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                Color c = _color;
                c.a *= Mathf.Lerp(0.45f, 1f, (float)_target.Shield / _startShield);
                _block.SetColor(BaseColorId, c);
                _renderer.SetPropertyBlock(_block);
            }
        }

        void IPoolable.OnSpawned() { _age = 0f; }
        void IPoolable.OnDespawned() { _target = null; }
    }
}
