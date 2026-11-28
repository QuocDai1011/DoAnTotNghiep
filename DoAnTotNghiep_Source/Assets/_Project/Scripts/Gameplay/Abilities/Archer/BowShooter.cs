using MushroomHollow.Core;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Archer
{
    /// <summary>
    /// Đòn thường của Cung Thủ Lá: bắn tên theo hướng chuột, giữ để bắn liên tục (2,5 phát/giây), tầm 14 m, 12 sát thương mỗi mũi.
    /// Nội tại "Mắt Diều Hâu": mục tiêu xa hơn 8 m nhận thêm 25% sát thương.
    /// Tập Trung: mũi trúng báo <see cref="PlayerEnergy.ReportPrimaryHit"/>, bay hết tầm mà trượt thì mất chuỗi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BowShooter : MonoBehaviour, IPrimaryAttack, IProjectileListener
    {
        [SerializeField] private Projectile _arrowPrefab;
        [SerializeField] private float _baseDamage = 12f;
        [SerializeField] private float _speed = 26f;
        [SerializeField] private float _range = 14f;
        [SerializeField] private float _radius = 0.3f;
        [SerializeField] private float _muzzleHeight = 1.1f;
        [SerializeField, Range(0f, 1f)] private float _moveSpeedWhileShooting = 0.85f;
        [Header("Mắt Diều Hâu")]
        [SerializeField] private bool _hawkEye = true;
        [SerializeField] private float _hawkEyeRange = 8f;
        [SerializeField] private float _hawkEyeBonus = 0.25f;

        private PlayerController _controller;
        private CombatStats _stats;
        private PlayerEnergy _energy;
        private CharacterAnimator _animator;
        private float _nextShot;
        private float _lastShot = -10f;

        public bool Suppressed { get; set; }
        public bool IsAttacking => Time.time - _lastShot < Interval * 0.6f;
        public float BaseDamage { get => _baseDamage; set => _baseDamage = value; }
        public Projectile ArrowPrefab => _arrowPrefab;
        public int ShotsFired { get; private set; }
        private float Interval => 1f / Mathf.Max(0.1f, _stats != null ? _stats.AttacksPerSecond : 2.5f);

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stats = GetComponent<CombatStats>();
            _energy = GetComponent<PlayerEnergy>();
            _animator = GetComponent<CharacterAnimator>();
            if (_arrowPrefab != null) PoolService.Prewarm(_arrowPrefab.gameObject, 8);
        }

        private void Update()
        {
            if (_controller.ActionSpeedMultiplier < 1f && !IsAttacking && !Suppressed) _controller.ActionSpeedMultiplier = 1f;
            if (Suppressed || _controller.IsDashing || Time.deltaTime <= 0f) return;
            PlayerInputData input = _controller.CurrentInput;
            if (!input.IsHeld(PlayerButtons.Attack) || Time.time < _nextShot) return;
            Fire(input.AimWorld.sqrMagnitude > 0.0001f ? input.AimWorld : transform.forward);
        }

        public void Fire(Vector3 direction)
        {
            if (_arrowPrefab == null) return;
            _nextShot = Time.time + Interval;
            _lastShot = Time.time;
            ShotsFired++;
            _controller.FaceImmediately(direction);
            _controller.ActionSpeedMultiplier = _moveSpeedWhileShooting;
            _animator?.PlayAction("Shoot", Interval);

            DamageInfo dmg = _stats != null ? _stats.CreatePrimaryDamage(_baseDamage, 2f) : DamageInfo.Simple(_baseDamage, Team.Player, gameObject);
            Vector3 origin = transform.position + Vector3.up * _muzzleHeight + direction.normalized * 0.5f;
            Projectile p = PoolService.Spawn(_arrowPrefab, origin, Quaternion.LookRotation(direction));
            p.Launch(origin, direction, Settings(_speed, _range, _radius, pierce: false), dmg, this);
        }

        /// <summary>Cấu hình đạn của Cung Thủ (Tên Xuyên dùng lại).</summary>
        public Projectile.LaunchSettings Settings(float speed, float range, float radius, bool pierce) => new()
        {
            Speed = speed,
            Range = range,
            Radius = radius,
            Pierce = pierce,
            TargetMask = PhysicsLayers.EnemyHurtboxMask,
            FarRange = _hawkEyeRange,
            FarBonus = _hawkEye ? _hawkEyeBonus : 0f,
            ReachBelow = _muzzleHeight - 0.1f, // quét từ tầm tay xuống sát đất: trúng cả slime nhỏ
        };

        public void CancelAttack() => _controller.ActionSpeedMultiplier = 1f;

        void IProjectileListener.OnProjectileHit(Projectile projectile, Hurtbox target, in DamageInfo info, in DamageResult result)
        {
            if (!result.Blocked && _energy != null) _energy.ReportPrimaryHit();
        }

        void IProjectileListener.OnProjectileEnd(Projectile projectile, Vector3 position, bool hitAnything)
        {
            if (!hitAnything && _energy != null) _energy.ReportPrimaryMiss();
        }

        private void OnDisable()
        {
            if (_controller != null) _controller.ActionSpeedMultiplier = 1f;
        }
    }
}
