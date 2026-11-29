using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Items;
using UnityEngine;

namespace MushroomHollow.Gameplay.Rewards
{
    public enum PickupKind : byte { Gold = 0, Health = 1 }

    /// <summary>
    /// Đồ rơi trên sàn (lấy từ pool):
    /// - Hạt Vàng: tự bay về người chơi khi lại gần 3 m; phòng dọn xong thì mọi hạt còn lại tự bay về.
    /// - Quả máu nhỏ: phải đi qua mới nhặt (hồi 10% máu), chỉ nhặt khi đang thiếu máu để để dành lúc cần.
    /// </summary>
    public sealed class Pickup : MonoBehaviour, IPoolable
    {
        private static readonly List<Pickup> s_active = new();

        [SerializeField] private PickupKind _kind;
        [SerializeField] private float _magnetRadius = 3f;
        [SerializeField] private float _collectRadius = 0.7f;
        [SerializeField] private float _magnetSpeed = 9f;
        [SerializeField] private float _healPercent = 0.1f;
        [SerializeField] private Transform _visual;

        private int _value = 1;
        private Vector3 _velocity;
        private bool _attractAll;
        private float _age;

        public PickupKind Kind => _kind;
        public int Value => _value;
        public static IReadOnlyList<Pickup> Active => s_active;

        /// <summary>Phòng dọn xong: mọi Hạt Vàng còn trên sàn bay về người chơi.</summary>
        public static void AttractAllGold()
        {
            foreach (Pickup p in s_active) if (p._kind == PickupKind.Gold) p._attractAll = true;
        }

        public void Launch(int value, Vector3 popVelocity)
        {
            _value = Mathf.Max(1, value);
            _velocity = popVelocity;
            _age = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_visual != null) _visual.Rotate(0f, 180f * dt, 0f, Space.World);

            // Văng ra lúc rơi, tắt dần.
            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.position += _velocity * dt;
                _velocity = Vector3.Lerp(_velocity, Vector3.zero, 6f * dt);
            }

            Health target = NearestPlayer(out float dist);
            if (target == null) return;

            if (_kind == PickupKind.Gold)
            {
                bool magnet = _age > 0.35f && (_attractAll || dist <= _magnetRadius);
                if (magnet)
                {
                    Vector3 to = target.transform.position + Vector3.up * 0.5f - transform.position;
                    float speed = _magnetSpeed * (1f + _age);
                    transform.position += to.normalized * Mathf.Min(to.magnitude, speed * dt);
                }
                if (dist <= _collectRadius && target.TryGetComponent(out Wallet wallet))
                {
                    wallet.AddGold(_value);
                    PoolService.Release(gameObject);
                }
            }
            else if (dist <= _collectRadius && target.Current < target.Max)
            {
                target.Heal(Mathf.Max(1, Mathf.RoundToInt(target.Max * _healPercent)));
                PoolService.Release(gameObject);
            }
        }

        private Health NearestPlayer(out float distance)
        {
            distance = float.PositiveInfinity;
            Health best = null;
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsProxy || p.IsDead) continue;
                Vector3 d = p.transform.position - transform.position;
                d.y = 0f;
                float m = d.magnitude;
                if (m < distance) { distance = m; best = p; }
            }
            return best;
        }

        private void OnEnable() => s_active.Add(this);
        private void OnDisable() => s_active.Remove(this);

        void IPoolable.OnSpawned() { _attractAll = false; _age = 0f; }
        void IPoolable.OnDespawned() { _velocity = Vector3.zero; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_active.Clear();
    }
}
