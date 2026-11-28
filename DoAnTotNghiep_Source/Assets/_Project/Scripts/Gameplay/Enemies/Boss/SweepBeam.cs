using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Một tia sáng pha lê quét ngang phòng (Nhện Pha Lê phase 3). Gốc ở tâm boss, quay đều quanh trục đứng;
    /// tia dừng ở tường (raycast). <see cref="_telegraphTime"/> giây đầu chỉ là vệt mảnh đỏ (báo trước, chưa gây sát thương),
    /// sau đó bật thành tia sáng dày, người chơi chạm tia mất máu mỗi <see cref="_tickInterval"/> giây.
    /// Nhiều tia lệch góc đều nhau tạo các "khe" để né.
    /// </summary>
    public sealed class SweepBeam : MonoBehaviour, IPoolable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Transform _beam;
        [SerializeField] private Renderer _renderer;
        [SerializeField] private Color _telegraphColor = new(1f, 0.3f, 0.25f, 0.5f);
        [SerializeField] private Color _activeColor = new(0.75f, 0.9f, 1f, 0.9f);
        [SerializeField] private float _telegraphWidth = 0.15f;
        [SerializeField] private float _activeWidth = 0.9f;
        [SerializeField] private float _height = 1f;
        [SerializeField] private float _maxLength = 16f;
        [SerializeField] private float _tickInterval = 0.5f;

        private readonly Dictionary<Health, float> _nextHit = new();
        private MaterialPropertyBlock _block;
        private Transform _origin;
        private DamageInfo _damage;
        private float _angle, _speed, _timer, _telegraphTime, _activeTime;
        private bool _running;

        public bool IsRunning => _running;
        public bool IsDamaging => _running && _timer >= _telegraphTime;
        public float Angle => _angle;
        public float Length { get; private set; }

        public void Begin(Transform origin, float startAngle, float degreesPerSecond, float telegraphTime, float activeTime, in DamageInfo damage)
        {
            _origin = origin;
            _angle = startAngle;
            _speed = degreesPerSecond;
            _telegraphTime = telegraphTime;
            _activeTime = activeTime;
            _damage = damage;
            _timer = 0f;
            _running = true;
            _nextHit.Clear();
            Refresh();
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            PoolService.Release(gameObject);
        }

        private void Update()
        {
            if (!_running) return;
            if (_origin == null) { Stop(); return; }
            float dt = Time.deltaTime;
            _timer += dt;
            if (_timer >= _telegraphTime) _angle += _speed * dt; // báo trước: đứng yên để người chơi đọc hướng
            Refresh();
            if (IsDamaging) DamagePlayers();
            if (_timer >= _telegraphTime + _activeTime) Stop();
        }

        private Vector3 Direction => Quaternion.Euler(0f, _angle, 0f) * Vector3.forward;

        private void Refresh()
        {
            Vector3 start = _origin.position + Vector3.up * _height;
            Vector3 dir = Direction;
            Length = Physics.Raycast(start, dir, out RaycastHit hit, _maxLength, 1 << PhysicsLayers.Environment, QueryTriggerInteraction.Ignore)
                ? hit.distance : _maxLength;
            bool active = _timer >= _telegraphTime;
            float width = active ? _activeWidth : _telegraphWidth;
            transform.SetPositionAndRotation(start, Quaternion.LookRotation(dir));
            if (_beam != null)
            {
                _beam.localPosition = Vector3.forward * (Length * 0.5f);
                _beam.localScale = new Vector3(width, active ? width * 0.6f : 0.05f, Length);
            }
            if (_renderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                Color c = active ? _activeColor : _telegraphColor;
                if (!active) c.a *= 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(_timer * 12f)); // nhấp nháy
                _block.SetColor(BaseColorId, c);
                _renderer.SetPropertyBlock(_block);
            }
        }

        private void DamagePlayers()
        {
            Vector3 a = _origin.position;
            Vector3 dir = Direction;
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead) continue;
                Vector3 d = p.transform.position - a;
                d.y = 0f;
                float along = Vector3.Dot(d, dir);
                if (along < 0f || along > Length) continue;
                float side = (d - dir * along).magnitude;
                if (side > _activeWidth * 0.5f + 0.35f) continue; // +0,35: thân người chơi
                if (_nextHit.TryGetValue(p, out float next) && Time.time < next) continue;
                _nextHit[p] = Time.time + _tickInterval;
                Hurtbox hb = p.GetComponentInChildren<Hurtbox>();
                if (hb == null) continue;
                DamageInfo info = _damage;
                info.Direction = Vector3.Cross(Vector3.up, dir) * Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, dir), d));
                info.HitPoint = p.transform.position + Vector3.up;
                hb.ReceiveHit(info);
            }
        }

        void IPoolable.OnSpawned() { _running = false; }
        void IPoolable.OnDespawned() { _running = false; _origin = null; }
    }
}
