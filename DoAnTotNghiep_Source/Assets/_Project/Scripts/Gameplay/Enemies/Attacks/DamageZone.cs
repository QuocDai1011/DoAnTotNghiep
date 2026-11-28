using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Vùng gây sát thương theo thời gian trên mặt đất (vũng độc của Nấm Phun: 3 s).
    /// Cứ <see cref="_tickInterval"/> s gây <see cref="_tickDamage"/> cho mục tiêu đứng trong vùng.
    /// Sát thương theo thời gian không nháy trắng, không bật lùi (cờ NoHitReaction).
    /// Nhiều vũng chồng lên nhau KHÔNG cộng dồn: mỗi mục tiêu chỉ nhận một nhịp độc mỗi khoảng tick.
    /// </summary>
    public sealed class DamageZone : MonoBehaviour, IPoolable
    {
        private static readonly Collider[] s_hits = new Collider[16];
        private static readonly Dictionary<Health, float> s_nextTickFor = new();

        [SerializeField] private float _radius = 1.1f;
        [SerializeField] private float _lifetime = 3f;
        [SerializeField] private float _tickInterval = 0.5f;
        [SerializeField] private float _tickDamage = 2f;
        [SerializeField] private DamageType _damageType = DamageType.Poison;
        [SerializeField] private LayerMask _targetLayers = PhysicsLayers.PlayerHurtboxMask;
        [SerializeField] private GroundDisc _disc;

        private float _spawnTime, _nextTick;
        private GameObject _source;
        private Team _sourceTeam = Team.Enemy;

        public float Radius => _radius;

        public void Activate(GameObject source, Team sourceTeam)
        {
            _source = source;
            _sourceTeam = sourceTeam;
            _spawnTime = Time.time;
            _nextTick = Time.time + 0.15f; // vừa rơi xuống thì chưa cắn ngay
        }

        private void Update()
        {
            float age = Time.time - _spawnTime;
            if (age >= _lifetime)
            {
                PoolService.Release(gameObject);
                return;
            }

            if (_disc != null)
            {
                float grow = Mathf.Clamp01(age / 0.15f);
                float shrink = Mathf.Clamp01((_lifetime - age) / 0.4f);
                _disc.SetRadius(_radius * grow * Mathf.Lerp(0.6f, 1f, shrink));
                Color c = _disc.BaseColor;
                c.a *= shrink;
                _disc.SetColor(c);
            }

            if (Time.time < _nextTick) return;
            _nextTick = Time.time + _tickInterval;
            Tick();
        }

        private void Tick()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.5f, _radius, s_hits, _targetLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider col = s_hits[i];
                s_hits[i] = null;
                if (!col.TryGetComponent(out Hurtbox hurtbox)) continue;
                Health h = hurtbox.Health;
                if (h == null || h.IsDead || h.Team == _sourceTeam) continue;

                // Kiểm tra theo mặt phẳng: vũng là hình tròn trên sàn, không phải hình cầu.
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > _radius * _radius) continue;

                if (s_nextTickFor.TryGetValue(h, out float next) && Time.time < next) continue;
                s_nextTickFor[h] = Time.time + _tickInterval * 0.95f;

                DamageInfo info = DamageInfo.Simple(_tickDamage, _sourceTeam, _source);
                info.Type = _damageType;
                info.Flags = DamageFlags.NoHitReaction;
                info.HitPoint = h.transform.position;
                hurtbox.ReceiveHit(info);
            }
        }

        void IPoolable.OnSpawned()
        {
            _spawnTime = Time.time;
            if (_disc != null) _disc.SetRadius(0.01f);
        }

        void IPoolable.OnDespawned() { }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_nextTickFor.Clear();

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, _radius);
        }
#endif
    }
}
