using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Sóng chấn lan ra từ chỗ boss đáp đất: vành khuyên to dần từ 0 tới <see cref="_maxRadius"/>.
    /// Người chơi bị vành quét qua thì trúng một lần; lướt né (bất tử) đúng lúc vành đi qua thì tránh được.
    /// </summary>
    public sealed class BossShockwave : MonoBehaviour, IPoolable
    {
        [SerializeField] private Transform _ring;
        [SerializeField] private float _maxRadius = 8f;
        [SerializeField] private float _duration = 1.1f;
        [SerializeField] private float _thickness = 0.7f;

        private readonly HashSet<Health> _passed = new();
        private DamageInfo _damage;
        private float _age;
        private bool _active;

        public float CurrentRadius => _maxRadius * Mathf.Clamp01(_age / _duration);

        private void Awake()
        {
            // Lưới vành khuyên tạo bằng code (không lưu được vào prefab) → gán lúc chạy.
            if (_ring != null && _ring.TryGetComponent(out MeshFilter mf)) mf.sharedMesh = GroundDisc.RingMesh;
        }

        public void Activate(in DamageInfo damage)
        {
            _damage = damage;
            _age = 0f;
            _passed.Clear();
            _active = true;
        }

        private void Update()
        {
            if (!_active) return;
            _age += Time.deltaTime;
            float r = CurrentRadius;
            if (_ring != null) _ring.localScale = new Vector3(Mathf.Max(0.01f, r), 1f, Mathf.Max(0.01f, r));

            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead || _passed.Contains(p)) continue;
                Vector3 d = p.transform.position - transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > r + _thickness * 0.5f || dist < r - _thickness) continue;
                _passed.Add(p); // vành đã quét qua người này (trúng hoặc né)
                DamageInfo info = _damage;
                info.Direction = dist > 0.01f ? d / dist : Vector3.forward;
                info.HitPoint = p.transform.position + Vector3.up;
                Hurtbox hb = p.GetComponentInChildren<Hurtbox>();
                if (hb != null) hb.ReceiveHit(info);
            }

            if (_age >= _duration)
            {
                _active = false;
                PoolService.Release(gameObject);
            }
        }

        void IPoolable.OnSpawned() { _active = false; if (_ring != null) _ring.localScale = new Vector3(0.01f, 1f, 0.01f); }
        void IPoolable.OnDespawned() { _active = false; }
    }
}
