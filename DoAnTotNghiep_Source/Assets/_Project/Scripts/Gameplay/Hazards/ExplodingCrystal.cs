using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Hazards
{
    /// <summary>
    /// Pha lê nổ (mối nguy Tầng 2, GDD mục 3): khối pha lê chắn đường; bị đánh trúng thì nứt sáng, vòng đỏ lớn dần
    /// trong <see cref="_fuse"/> giây rồi nổ bán kính <see cref="_radius"/> m, gây sát thương cả người chơi lẫn quái
    /// (người chơi có thể dụ quái lại gần rồi kích nổ). Pha lê gần đó cũng bị kích nổ theo dây chuyền.
    /// Máu thuộc phe Trung lập nên không tính là quái (không chặn dọn phòng, không rơi thưởng).
    /// Có thể đặt sẵn trong phòng mẫu hoặc lấy từ pool (Nhện Pha Lê mọc pha lê quanh phòng: <see cref="Grow"/>).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class ExplodingCrystal : MonoBehaviour, IPoolable
    {
        private static readonly List<ExplodingCrystal> s_active = new();
        public static IReadOnlyList<ExplodingCrystal> Active => s_active;

        [SerializeField] private Transform _visual;
        [SerializeField] private Collider _solid;
        [SerializeField] private NavMeshObstacle _obstacle;
        [SerializeField] private Collider _hurtbox;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private GameObject _explosionVfx;
        [SerializeField] private float _fuse = 1f;
        [SerializeField] private float _radius = 3f;
        [SerializeField] private float _damageToPlayers = 18f;
        [SerializeField] private float _damageToEnemies = 45f;
        [SerializeField] private float _knockback = 8f;
        [SerializeField] private float _growTime = 0.6f;
        [Tooltip("Lấy từ pool (pha lê do boss mọc): nổ xong thì trả về pool thay vì nằm lại.")]
        [SerializeField] private bool _pooled;

        private Health _health;
        private GroundTelegraph _telegraph;
        private Vector3 _baseScale = Vector3.one;
        private float _armedAt = -1f, _growStart = -1f;
        private bool _exploded;

        public bool IsArmed => _armedAt >= 0f;
        public bool HasExploded => _exploded;
        public float Radius => _radius;
        public Health Health => _health;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _health.Team = Team.Neutral;
            if (_visual != null) _baseScale = _visual.localScale;
            if (_telegraphPrefab != null) PoolService.Prewarm(_telegraphPrefab, 1);
            if (_explosionVfx != null) PoolService.Prewarm(_explosionVfx, 1);
        }

        private void OnEnable()
        {
            if (!s_active.Contains(this)) s_active.Add(this);
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            s_active.Remove(this);
            _health.Died -= OnDied;
            HideTelegraph();
        }

        private void OnDied(Health _) => Arm(_fuse);

        /// <summary>Bắt đầu đếm ngược nổ (bị đánh, hoặc bị pha lê bên cạnh kích nổ).</summary>
        public void Arm(float fuse)
        {
            if (_exploded || IsArmed) return;
            _armedAt = Time.time;
            _fuse = Mathf.Max(0.05f, fuse);
            _telegraph = GroundTelegraph.Spawn(_telegraphPrefab, transform.position, _radius);
        }

        /// <summary>Pha lê mọc lên từ mặt đất (dùng lại từ pool).</summary>
        public void Grow()
        {
            _exploded = false;
            _armedAt = -1f;
            _growStart = Time.time;
            _health.ResetHealth();
            SetSolid(true);
            if (_visual != null) { _visual.gameObject.SetActive(true); _visual.localScale = Vector3.one * 0.01f; }
        }

        private void Update()
        {
            if (_visual != null && _growStart >= 0f)
            {
                float g = Mathf.Clamp01((Time.time - _growStart) / _growTime);
                _visual.localScale = _baseScale * Mathf.Max(0.01f, EaseOutBack(g));
                if (g >= 1f) _growStart = -1f;
            }
            if (!IsArmed || _exploded) return;
            float t = Mathf.Clamp01((Time.time - _armedAt) / _fuse);
            if (_telegraph != null) _telegraph.Show(transform.position, _radius, t);
            if (_visual != null)
            {
                // Nứt sáng: rung + phồng nhịp nhanh dần.
                float pulse = 1f + 0.12f * t * Mathf.Abs(Mathf.Sin(Time.time * Mathf.Lerp(10f, 40f, t)));
                _visual.localScale = _baseScale * pulse;
                _visual.localPosition = new Vector3(Mathf.Sin(Time.time * 60f), 0f, Mathf.Cos(Time.time * 53f)) * (0.04f * t);
            }
            if (t >= 1f) Explode();
        }

        public void Explode()
        {
            if (_exploded) return;
            _exploded = true;
            _armedAt = -1f;
            HideTelegraph();
            CameraShake.Shake(0.45f);
            if (_explosionVfx != null) PooledVfx.Play(_explosionVfx, transform.position + Vector3.up * 0.5f);

            // Trúng cả người chơi lẫn quái (phe Trung lập không bị loại trừ ngoài chính các pha lê).
            List<Hurtbox> targets = AreaDamage.Query(transform.position, _radius,
                PhysicsLayers.PlayerHurtboxMask | PhysicsLayers.EnemyHurtboxMask, Team.Neutral);
            foreach (Hurtbox hb in targets.ToArray())
            {
                Vector3 d = hb.Health.transform.position - transform.position;
                d.y = 0f;
                var info = new DamageInfo
                {
                    Source = gameObject,
                    SourceTeam = Team.Neutral,
                    BaseDamage = hb.Team == Team.Player ? _damageToPlayers : _damageToEnemies,
                    CritMultiplier = 1f,
                    Knockback = _knockback,
                    Direction = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward,
                    HitPoint = hb.transform.position + Vector3.up,
                };
                hb.ReceiveHit(info);
            }

            // Dây chuyền: pha lê khác trong vùng nổ sau 0,25 s.
            for (int i = s_active.Count - 1; i >= 0; i--)
            {
                ExplodingCrystal c = s_active[i];
                if (c == this || c._exploded || c.IsArmed) continue;
                Vector3 d = c.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude <= _radius) c.Arm(0.25f);
            }

            SetSolid(false);
            if (_visual != null) { _visual.localPosition = Vector3.zero; _visual.gameObject.SetActive(false); }
            if (_pooled) PoolService.Release(gameObject);
        }

        private void SetSolid(bool on)
        {
            if (_solid != null) _solid.enabled = on;
            if (_obstacle != null) _obstacle.enabled = on;
            if (_hurtbox != null) _hurtbox.enabled = on;
        }

        private void HideTelegraph()
        {
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        void IPoolable.OnSpawned() => Grow();
        void IPoolable.OnDespawned() { _armedAt = -1f; HideTelegraph(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_active.Clear();
    }
}
