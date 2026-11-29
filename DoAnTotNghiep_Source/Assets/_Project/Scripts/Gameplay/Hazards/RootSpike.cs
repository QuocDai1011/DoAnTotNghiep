using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Hazards
{
    /// <summary>
    /// Rễ đâm từ dưới đất (mối nguy Tầng 3 + đòn "rễ đâm theo hàng" của Trái Tim Mốc):
    /// vòng đỏ báo trước <see cref="_warn"/> giây → cụm rễ nhọn trồi lên gây sát thương vùng → rút xuống.
    /// - Đặt sẵn trong phòng (<see cref="_repeatInterval"/> &gt; 0): đâm lặp lại theo nhịp, lệch pha theo vị trí.
    /// - Lấy từ pool (boss): gọi <see cref="Erupt"/> một lần rồi tự trả về pool.
    /// Bẫy đặt sẵn là phe Trung lập (trúng cả quái); rễ của boss chỉ trúng người chơi.
    /// </summary>
    public sealed class RootSpike : MonoBehaviour, IPoolable
    {
        private enum Step { Idle, Warn, Up, Down }

        [SerializeField] private Transform _roots;
        [SerializeField] private GameObject _telegraphPrefab;
        [SerializeField] private float _radius = 1.3f;
        [SerializeField] private float _warn = 0.9f;
        [SerializeField] private float _upTime = 0.6f;
        [SerializeField] private float _damage = 15f;
        [SerializeField] private float _knockback = 6f;
        [Tooltip("> 0: bẫy đặt sẵn, đâm lặp lại mỗi chừng này giây. 0: dùng một lần (pool).")]
        [SerializeField] private float _repeatInterval;
        [SerializeField] private bool _hitsEnemies = true;

        private Step _step;
        private float _timer, _nextAt;
        private GroundTelegraph _telegraph;
        private DamageInfo _info;
        private int _mask;
        private bool _pooled;

        public bool IsDamaging => _step == Step.Up;
        public int Eruptions { get; private set; }
        public float Radius => _radius;

        private void Start()
        {
            if (_repeatInterval > 0f && !_pooled)
            {
                // Lệch pha theo vị trí để các bẫy trong cùng phòng không đâm cùng lúc.
                float phase = Mathf.Abs(Mathf.Sin(transform.position.x * 12.9898f + transform.position.z * 78.233f)) % 1f;
                _nextAt = Time.time + 1.5f + phase * _repeatInterval;
                _info = Damage(gameObject, Team.Neutral, _damage);
                _info.Knockback = _knockback;
                _mask = _hitsEnemies ? PhysicsLayers.PlayerHurtboxMask | PhysicsLayers.EnemyHurtboxMask : PhysicsLayers.PlayerHurtboxMask;
            }
            SetRoots(0f);
        }

        /// <summary>Đâm một lần (boss). <paramref name="delay"/>: thời gian báo trước.</summary>
        public void Erupt(float delay, float radius, in DamageInfo damage, bool hitsEnemies)
        {
            _pooled = true;
            _repeatInterval = 0f;
            _warn = Mathf.Max(0.2f, delay);
            _radius = radius;
            _info = damage;
            _mask = hitsEnemies ? PhysicsLayers.PlayerHurtboxMask | PhysicsLayers.EnemyHurtboxMask : PhysicsLayers.PlayerHurtboxMask;
            Begin();
        }

        private void Begin()
        {
            _step = Step.Warn;
            _timer = 0f;
            _telegraph = GroundTelegraph.Spawn(_telegraphPrefab, transform.position, _radius);
        }

        private void Update()
        {
            if (_step == Step.Idle)
            {
                if (_repeatInterval > 0f && !_pooled && Time.time >= _nextAt && AnyPlayerNear()) Begin();
                return;
            }
            _timer += Time.deltaTime;
            switch (_step)
            {
                case Step.Warn:
                    if (_telegraph != null) _telegraph.Show(transform.position, _radius, _timer / _warn);
                    SetRoots(Mathf.Clamp01(_timer / _warn) * 0.12f); // ngọn rễ nhú lên báo hiệu
                    if (_timer < _warn) return;
                    HideTelegraph();
                    _step = Step.Up;
                    _timer = 0f;
                    Eruptions++;
                    CameraShake.Shake(0.2f);
                    Hit();
                    return;
                case Step.Up:
                    SetRoots(Mathf.Min(1f, _timer / 0.08f));
                    if (_timer < _upTime) return;
                    _step = Step.Down;
                    _timer = 0f;
                    return;
                case Step.Down:
                    SetRoots(1f - Mathf.Clamp01(_timer / 0.3f));
                    if (_timer < 0.3f) return;
                    _step = Step.Idle;
                    _nextAt = Time.time + _repeatInterval;
                    if (_pooled) PoolService.Release(gameObject);
                    return;
            }
        }

        private void Hit()
        {
            List<Hurtbox> targets = AreaDamage.Query(transform.position, _radius, _mask, _info.SourceTeam);
            foreach (Hurtbox hb in targets.ToArray())
            {
                DamageInfo info = _info;
                Vector3 d = hb.Health.transform.position - transform.position;
                d.y = 0f;
                info.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
                info.HitPoint = hb.transform.position + Vector3.up;
                hb.ReceiveHit(info);
            }
        }

        /// <summary>Bẫy chỉ chạy khi có người chơi trong 14 m (phòng đang chơi), tránh rung camera ở phòng bên cạnh.</summary>
        private bool AnyPlayerNear()
        {
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
                if (players[i] != null && !players[i].IsDead && (players[i].transform.position - transform.position).sqrMagnitude < 14f * 14f) return true;
            return false;
        }

        private void SetRoots(float t)
        {
            if (_roots == null) return;
            _roots.localScale = new Vector3(_radius / 1.3f, Mathf.Max(0.01f, t), _radius / 1.3f);
        }

        private void HideTelegraph()
        {
            if (_telegraph != null) _telegraph.Hide();
            _telegraph = null;
        }

        public static DamageInfo Damage(GameObject source, Team team, float amount) => new()
        {
            Source = source,
            SourceTeam = team,
            BaseDamage = amount,
            CritMultiplier = 1f,
            Knockback = 6f,
        };

        private void OnDisable() => HideTelegraph();

        void IPoolable.OnSpawned() { _step = Step.Idle; SetRoots(0f); }
        void IPoolable.OnDespawned() { _step = Step.Idle; HideTelegraph(); }
    }
}
