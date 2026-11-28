using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn của Golem Đá Nhỏ (Tank, GDD mục 5): giơ tay 1 s (hình nón đỏ <see cref="_angle"/>° dài <see cref="_radius"/> m lớn dần),
    /// đập đất tạo sóng chấn theo hình nón: trúng mọi người chơi trong nón, bật lùi mạnh. Hướng khóa ở 30% cuối.
    /// </summary>
    public sealed class GolemSlamAttack : EnemyAttack
    {
        [SerializeField] private GameObject _conePrefab;
        [SerializeField] private GameObject _impactVfx;
        [SerializeField] private float _radius = 5f;
        [SerializeField] private float _angle = 60f;
        [SerializeField] private float _windup = 1f;
        [SerializeField] private float _recover = 0.8f;
        [SerializeField] private float _knockback = 9f;

        private float _timer;
        private bool _slammed, _running;
        private Vector3 _dir;
        private ConeTelegraph _cone;
        private EnemyVisual _visual;

        public float Radius => _radius;
        public float Angle => _angle;

        private void Awake()
        {
            _visual = GetComponentInChildren<EnemyVisual>();
            if (_conePrefab != null) Core.PoolService.Prewarm(_conePrefab, 1);
            if (_impactVfx != null) Core.PoolService.Prewarm(_impactVfx, 1);
        }

        protected override void OnBegin()
        {
            _timer = 0f;
            _slammed = false;
            _running = true;
            _dir = FlatDirectionToTarget();
            _cone = ConeTelegraph.Spawn(_conePrefab, transform.position, _dir, _radius, _angle);
        }

        protected override void OnCancel() => Cleanup();

        private void Update()
        {
            if (!_running) return;
            _timer += Time.deltaTime;
            if (!_slammed)
            {
                float t = Mathf.Clamp01(_timer / _windup);
                if (t < 0.7f) _dir = FlatDirectionToTarget();
                transform.rotation = Quaternion.LookRotation(_dir);
                if (_visual != null) _visual.SetTelegraph(t);
                if (_cone != null) _cone.Show(transform.position, _dir, _radius, _angle, t);
                if (_timer < _windup) return;
                Slam();
            }
            if (_timer >= _windup + _recover) { Cleanup(); Finish(); }
        }

        private void Slam()
        {
            _slammed = true;
            if (_visual != null) _visual.SetTelegraph(0f);
            HideCone();
            CameraShake.Shake(0.5f);
            if (_impactVfx != null) PooledVfx.Play(_impactVfx, transform.position + _dir * (_radius * 0.5f));

            DamageInfo template = MakeDamage(_knockback);
            List<Hurtbox> targets = AreaDamage.Query(transform.position, _radius, PhysicsLayers.PlayerHurtboxMask, Team.Enemy);
            foreach (Hurtbox hb in targets.ToArray())
            {
                if (!ConeTelegraph.InCone(transform.position, _dir, _radius, _angle, hb.Health.transform.position)) continue;
                DamageInfo info = template;
                Vector3 d = hb.Health.transform.position - transform.position;
                d.y = 0f;
                info.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : _dir;
                info.HitPoint = hb.transform.position + Vector3.up;
                hb.ReceiveHit(info);
            }
        }

        private void HideCone()
        {
            if (_cone != null) _cone.Hide();
            _cone = null;
        }

        private void Cleanup()
        {
            _running = false;
            if (_visual != null) _visual.SetTelegraph(0f);
            HideCone();
        }

        private void OnDisable() => Cleanup();
    }
}
