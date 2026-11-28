using System.Collections.Generic;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Mage
{
    /// <summary>
    /// Đòn thường của Pháp Sư Đom Đóm: tia sáng tức thời (2 lần/giây, tầm 10 m, 10 sát thương),
    /// tự bám nhẹ vào quái gần hướng chuột (hình nón 15°); không có quái thì bắn thẳng tới vật cản đầu tiên.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FireflyBeam : MonoBehaviour, IPrimaryAttack
    {
        [SerializeField] private float _baseDamage = 10f;
        [SerializeField] private float _range = 10f;
        [SerializeField] private float _homingAngle = 15f;
        [SerializeField] private float _beamRadius = 0.35f;
        [SerializeField] private float _muzzleHeight = 1.2f;
        [SerializeField] private float _beamVisibleTime = 0.09f;
        [SerializeField] private LineRenderer _line;

        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        private PlayerController _controller;
        private CombatStats _stats;
        private CharacterAnimator _animator;
        private float _nextShot, _lastShot = -10f, _hideAt;

        public bool Suppressed { get; set; }
        public bool IsAttacking => Time.time - _lastShot < Interval * 0.5f;
        public float BaseDamage { get => _baseDamage; set => _baseDamage = value; }
        public int HitsLanded { get; private set; }
        private float Interval => 1f / Mathf.Max(0.1f, _stats != null ? _stats.AttacksPerSecond : 2f);

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stats = GetComponent<CombatStats>();
            _animator = GetComponent<CharacterAnimator>();
            if (_line != null) _line.enabled = false;
        }

        private void Update()
        {
            if (_line != null && _line.enabled && Time.time >= _hideAt) _line.enabled = false;
            if (Suppressed || _controller.IsDashing || Time.deltaTime <= 0f) return;
            PlayerInputData input = _controller.CurrentInput;
            if (!input.IsHeld(PlayerButtons.Attack) || Time.time < _nextShot) return;
            Fire(input.AimWorld.sqrMagnitude > 0.0001f ? input.AimWorld : transform.forward);
        }

        public void Fire(Vector3 aim)
        {
            _nextShot = Time.time + Interval;
            _lastShot = Time.time;
            aim.y = 0f;
            aim.Normalize();
            Vector3 origin = transform.position + Vector3.up * _muzzleHeight;

            Hurtbox target = FindHomingTarget(origin, aim);
            Vector3 dir = aim;
            if (target != null)
            {
                dir = target.transform.position - transform.position;
                dir.y = 0f;
                dir.Normalize();
            }
            _controller.FaceImmediately(dir);
            _animator?.PlayAction("Cast", Interval);

            // Tia dừng ở vật cản hoặc quái đầu tiên trên đường đi.
            float length = _range;
            if (Physics.SphereCast(origin, 0.1f, dir, out RaycastHit wall, _range, 1 << PhysicsLayers.Environment, QueryTriggerInteraction.Ignore))
                length = wall.distance;
            Hurtbox first = null;
            // Quét bằng capsule đứng (từ tầm tay xuống sát đất) để trúng cả quái thấp như slime nhỏ.
            Vector3 low = origin - Vector3.up * (_muzzleHeight - 0.1f);
            int n = Physics.CapsuleCastNonAlloc(origin, low, _beamRadius, dir, s_hits, length, PhysicsLayers.EnemyHurtboxMask, QueryTriggerInteraction.Collide);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (!s_hits[i].collider.TryGetComponent(out Hurtbox hb) || hb.Health == null || hb.Health.IsDead) continue;
                float dist = s_hits[i].distance <= 0f ? 0f : s_hits[i].distance;
                if (dist < best) { best = dist; first = hb; }
            }
            Vector3 end = origin + dir * (first != null ? Mathf.Max(0.5f, best + 0.3f) : length);

            if (first != null)
            {
                DamageInfo dmg = _stats != null ? _stats.CreatePrimaryDamage(_baseDamage, 1.5f, DamageType.Fire) : DamageInfo.Simple(_baseDamage, Team.Player, gameObject);
                dmg.Direction = dir;
                dmg.HitPoint = end;
                if (!first.ReceiveHit(dmg).Blocked) HitsLanded++;
            }
            ShowBeam(origin + dir * 0.4f, end);
        }

        private Hurtbox FindHomingTarget(Vector3 origin, Vector3 aim)
        {
            IReadOnlyList<Health> enemies = CombatRegistry.Enemies;
            Hurtbox best = null;
            float bestAngle = _homingAngle;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health e = enemies[i];
                if (e == null || e.IsDead) continue;
                Vector3 to = e.transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude > _range) continue;
                float angle = Vector3.Angle(aim, to);
                if (angle > bestAngle) continue;
                if (Physics.Raycast(origin, to.normalized, to.magnitude, 1 << PhysicsLayers.Environment, QueryTriggerInteraction.Ignore)) continue;
                Hurtbox hb = e.GetComponentInChildren<Hurtbox>();
                if (hb == null) continue;
                bestAngle = angle;
                best = hb;
            }
            return best;
        }

        private void ShowBeam(Vector3 from, Vector3 to)
        {
            if (_line == null) return;
            _line.positionCount = 2;
            _line.SetPosition(0, from);
            _line.SetPosition(1, to);
            _line.enabled = true;
            _hideAt = Time.time + _beamVisibleTime;
        }

        public void CancelAttack() { }

        private void OnDisable()
        {
            if (_line != null) _line.enabled = false;
        }
    }
}
