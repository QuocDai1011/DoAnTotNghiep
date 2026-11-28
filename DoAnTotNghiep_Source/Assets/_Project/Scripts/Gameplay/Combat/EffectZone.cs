using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>
    /// Vùng hiệu ứng trên mặt sàn dùng chung cho kỹ năng người chơi (lấy từ pool, cấu hình bằng dữ liệu):
    /// Mưa Tên (sát thương mỗi 0,25 s), Bẫy Dây Leo (trói chân 1 lần mỗi quái), vùng làm chậm của Dịch Chuyển,
    /// Vòng Sáng Chữa Lành (hồi máu đồng đội + làm chậm quái).
    /// </summary>
    public sealed class EffectZone : MonoBehaviour, IPoolable
    {
        public struct Settings
        {
            public float Radius;
            public float Lifetime;
            public float TickInterval;
            /// <summary>Sát thương mỗi nhịp lên kẻ địch (BaseDamage = 0: không gây sát thương).</summary>
            public DamageInfo Damage;
            public bool HasStatus;
            public StatusType Status;
            public float StatusDuration;
            public float StatusMagnitude;
            /// <summary>Mỗi kẻ địch chỉ bị hiệu ứng 1 lần (bẫy).</summary>
            public bool OncePerTarget;
            /// <summary>Hồi máu đồng đội mỗi nhịp, tính theo % máu tối đa.</summary>
            public float HealPercentPerTick;
            public Color Color;
        }

        private static readonly Collider[] s_buffer = new Collider[32];

        [SerializeField] private GroundDisc _disc;

        private readonly HashSet<Health> _affected = new();
        private Settings _s;
        private GameObject _source;
        private Team _team;
        private float _age, _nextTick;
        private bool _active;

        public float Radius => _s.Radius;
        public bool IsActive => _active;

        public static EffectZone Spawn(EffectZone prefab, Vector3 position, in Settings settings, GameObject source, Team team)
        {
            if (prefab == null) return null;
            EffectZone z = PoolService.Spawn(prefab, position, Quaternion.identity);
            z.Activate(settings, source, team);
            return z;
        }

        public void Activate(in Settings settings, GameObject source, Team team)
        {
            _s = settings;
            _source = source;
            _team = team;
            _age = 0f;
            _nextTick = 0f;
            _affected.Clear();
            _active = true;
            if (_disc != null) _disc.SetColor(settings.Color);
        }

        private void Update()
        {
            if (!_active) return;
            _age += Time.deltaTime;
            if (_disc != null)
            {
                float grow = Mathf.Clamp01(_age / 0.12f), fade = Mathf.Clamp01((_s.Lifetime - _age) / 0.3f);
                _disc.SetRadius(_s.Radius * grow);
                Color c = _s.Color;
                c.a *= fade;
                _disc.SetColor(c);
            }
            if (_age >= _nextTick)
            {
                _nextTick = _age + Mathf.Max(0.05f, _s.TickInterval);
                Tick();
            }
            if (_age >= _s.Lifetime)
            {
                _active = false;
                PoolService.Release(gameObject);
            }
        }

        private void Tick()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.6f, _s.Radius + 0.5f, s_buffer,
                PhysicsLayers.EnemyHurtboxMask | PhysicsLayers.PlayerHurtboxMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_buffer[i];
                s_buffer[i] = null;
                if (!c.TryGetComponent(out Hurtbox hb) || hb.Health == null || hb.Health.IsDead) continue;
                Health h = hb.Health;
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > _s.Radius + 0.3f) continue;

                bool ally = h.Team == _team;
                if (ally)
                {
                    if (_s.HealPercentPerTick > 0f) h.Heal(Mathf.Max(1, Mathf.RoundToInt(h.Max * _s.HealPercentPerTick)));
                    continue;
                }
                if (_s.OncePerTarget && !_affected.Add(h)) continue;
                if (_s.Damage.BaseDamage > 0f)
                {
                    DamageInfo info = _s.Damage;
                    info.HitPoint = h.transform.position + Vector3.up;
                    info.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
                    hb.ReceiveHit(info);
                }
                if (_s.HasStatus && h.TryGetComponent(out StatusEffectHandler st))
                    st.Apply(_s.Status, _s.StatusDuration, _source, _s.StatusMagnitude);
            }
        }

        void IPoolable.OnSpawned() { _active = false; if (_disc != null) _disc.SetRadius(0.01f); }
        void IPoolable.OnDespawned() { _active = false; _affected.Clear(); }
    }
}
