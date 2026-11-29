using MushroomHollow.Gameplay.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Hoạt ảnh bằng code cho model không có xương (slime, nấm tự dựng): co giãn (squash &amp; stretch),
    /// nảy khi di chuyển, phồng lên khi báo trước đòn, bay lên khi nhảy, rung khi bị choáng,
    /// mọc lên khi xuất hiện, teo lại khi chết. Chỉ chỉnh transform của object con <see cref="_root"/>,
    /// không ảnh hưởng logic (root của quái vẫn do NavMeshAgent điều khiển).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyVisual : MonoBehaviour
    {
        [SerializeField] private Transform _root;
        [Header("Di chuyển")]
        [Tooltip("Độ cao nảy khi chạy (slime nảy, nấm gần như không).")]
        [SerializeField] private float _hopHeight = 0.12f;
        [SerializeField] private float _hopFrequency = 3.2f;
        [SerializeField] private float _idleBreath = 0.04f;
        [SerializeField] private float _referenceSpeed = 3.5f;
        [Header("Báo trước đòn")]
        [Tooltip("Thay đổi tỉ lệ (x,y,z) khi báo trước đòn ở mức tối đa. Slime: bẹt xuống; nấm: phồng lên.")]
        [SerializeField] private Vector3 _telegraphScale = new(0.25f, -0.3f, 0.25f);
        [Header("Trúng đòn")]
        [SerializeField] private float _hitSquash = 0.18f;
        [SerializeField] private float _hitDuration = 0.14f;

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _basePosition;
        private NavMeshAgent _agent;
        private Health _health;
        private float _phase;
        private float _telegraph;
        private float _air;
        private float _stretch;
        private bool _stunned;
        private float _sink;
        private float _hitTime = -10f;
        private float _spawnStart, _spawnDuration;
        private float _deathStart = -1f, _deathDuration = 0.5f;

        private void Awake()
        {
            if (_root == null) _root = transform.childCount > 0 ? transform.GetChild(0) : transform;
            _baseScale = _root.localScale;
            _basePosition = _root.localPosition;
            _agent = GetComponentInParent<NavMeshAgent>();
            _health = GetComponentInParent<Health>();
            _phase = Random.value * 10f;
        }

        private void OnEnable()
        {
            if (_health != null) _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
        }

        private void OnDamaged(Health h, in DamageInfo info, in DamageResult result)
        {
            if (result.Amount > 0 && !info.Has(DamageFlags.NoHitReaction)) _hitTime = Time.time;
        }

        public void PlaySpawn(float duration)
        {
            ResetVisual();
            _spawnStart = Time.time;
            _spawnDuration = Mathf.Max(0.01f, duration);
        }

        public void PlayDeath(float duration)
        {
            _deathStart = Time.time;
            _deathDuration = Mathf.Max(0.05f, duration);
            _telegraph = 0f;
            _air = 0f;
            _stunned = false;
        }

        /// <summary>0 = bình thường, 1 = báo trước đòn tối đa.</summary>
        public void SetTelegraph(float t01) => _telegraph = Mathf.Clamp01(t01);

        /// <summary>Độ cao bay (m) và độ kéo dài thân (0..1) khi nhảy.</summary>
        public void SetAir(float height, float stretch01)
        {
            _air = Mathf.Max(0f, height);
            _stretch = Mathf.Clamp01(stretch01);
        }

        public void SetStunned(bool stunned) => _stunned = stunned;

        /// <summary>Tốc chạy 0..1 khi NavMeshAgent tắt (con rối co-op: tính từ vị trí ảnh chụp).</summary>
        public float ExternalSpeed01 { get; set; }

        /// <summary>Chui xuống đất: 0 = đứng trên mặt đất, 1 = chìm hẳn (Cung Thủ Rễ).</summary>
        public void SetSink(float t01) => _sink = Mathf.Clamp01(t01);

        public void ResetVisual()
        {
            _telegraph = _air = _stretch = 0f;
            _stunned = false;
            _sink = 0f;
            _deathStart = -1f;
            _hitTime = -10f;
            _spawnDuration = 0f;
            if (_root != null)
            {
                _root.localScale = _baseScale;
                _root.localPosition = _basePosition;
                _root.localRotation = Quaternion.identity;
            }
        }

        private void LateUpdate()
        {
            float now = Time.time;
            Vector3 scale = Vector3.one;
            Vector3 offset = Vector3.zero;
            Quaternion rot = Quaternion.identity;

            // Xuất hiện: mọc lên từ mặt đất, nảy quá một chút rồi về 1.
            if (_spawnDuration > 0f)
            {
                float t = Mathf.Clamp01((now - _spawnStart) / _spawnDuration);
                float s = EaseOutBack(t);
                scale *= Mathf.Max(0.01f, s);
                if (t >= 1f) _spawnDuration = 0f;
            }

            // Di chuyển: nảy theo tốc độ; đứng yên thì "thở".
            float speed01 = _agent != null && _agent.enabled ? Mathf.Clamp01(_agent.velocity.magnitude / Mathf.Max(0.1f, _referenceSpeed)) : ExternalSpeed01;
            _phase += Time.deltaTime * _hopFrequency * Mathf.Lerp(0.5f, 1.4f, speed01) * Mathf.PI * 2f;
            float wave = Mathf.Sin(_phase);
            offset.y += Mathf.Abs(wave) * _hopHeight * speed01;
            float breath = wave * Mathf.Lerp(_idleBreath, _idleBreath * 2.5f, speed01);
            scale = Vector3.Scale(scale, new Vector3(1f - breath * 0.5f, 1f + breath, 1f - breath * 0.5f));

            // Báo trước đòn.
            if (_telegraph > 0f)
            {
                float pulse = 1f + 0.08f * Mathf.Sin(now * 30f) * _telegraph;
                scale = Vector3.Scale(scale, (Vector3.one + _telegraphScale * _telegraph) * pulse);
            }

            // Bay khi nhảy: kéo dài theo trục đứng.
            if (_air > 0f || _stretch > 0f)
            {
                offset.y += _air;
                scale = Vector3.Scale(scale, new Vector3(1f - 0.2f * _stretch, 1f + 0.35f * _stretch, 1f - 0.2f * _stretch));
            }

            // Trúng đòn: bẹp nhanh rồi bật lại.
            float hitT = (now - _hitTime) / _hitDuration;
            if (hitT >= 0f && hitT < 1f)
            {
                float k = Mathf.Sin(hitT * Mathf.PI) * _hitSquash;
                scale = Vector3.Scale(scale, new Vector3(1f + k, 1f - k, 1f + k));
            }

            // Choáng: lắc qua lại.
            if (_stunned) rot = Quaternion.Euler(Mathf.Sin(now * 18f) * 8f, 0f, Mathf.Cos(now * 14f) * 8f);

            // Chết: phồng nhẹ rồi teo lại và lún xuống.
            if (_deathStart >= 0f)
            {
                float t = Mathf.Clamp01((now - _deathStart) / _deathDuration);
                float s = t < 0.2f ? 1f + t : Mathf.Lerp(1.2f, 0f, (t - 0.2f) / 0.8f);
                scale *= Mathf.Max(0.001f, s);
                offset.y -= t * 0.2f;
            }

            if (_sink > 0f)
            {
                scale = Vector3.Scale(scale, new Vector3(1f + 0.2f * _sink, Mathf.Max(0.02f, 1f - _sink), 1f + 0.2f * _sink));
                offset.y -= 0.25f * _sink;
            }

            _root.localScale = Vector3.Scale(_baseScale, scale);
            _root.localPosition = _basePosition + offset;
            _root.localRotation = rot;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
