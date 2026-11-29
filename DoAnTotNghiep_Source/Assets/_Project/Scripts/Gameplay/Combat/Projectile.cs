using MushroomHollow.Core;
using UnityEngine;

namespace MushroomHollow.Gameplay.Combat
{
    /// <summary>Nghe kết quả của một viên đạn (Cung Thủ tính chuỗi Tập Trung, Cầu Lửa nổ khi chạm).</summary>
    public interface IProjectileListener
    {
        void OnProjectileHit(Projectile projectile, Hurtbox target, in DamageInfo info, in DamageResult result);
        /// <summary>Đạn biến mất: <paramref name="hitAnything"/> = đã trúng ít nhất 1 mục tiêu.</summary>
        void OnProjectileEnd(Projectile projectile, Vector3 position, bool hitAnything);
    }

    /// <summary>
    /// Đạn của người chơi (TDD mục 4): lấy từ pool, di chuyển bằng code, SphereCast để không xuyên tường,
    /// OverlapSphereNonAlloc tìm hurtbox. Có thể xuyên mọi mục tiêu (Tên Xuyên).
    /// "Mắt Diều Hâu": mục tiêu cách điểm bắn xa hơn <see cref="LaunchSettings.FarRange"/> nhận thêm <see cref="LaunchSettings.FarBonus"/>.
    /// </summary>
    public sealed class Projectile : MonoBehaviour, IPoolable
    {
        private static readonly Collider[] s_hits = new Collider[16];

        public struct LaunchSettings
        {
            public float Speed;
            public float Range;
            public float Radius;
            public bool Pierce;
            public int TargetMask;
            public float FarRange;
            public float FarBonus;
            /// <summary>Tỉ lệ hình ảnh (0 = 1). Đạn lấy từ pool nên phải đặt lại mỗi lần bắn.</summary>
            public float Scale;
            /// <summary>
            /// Quét va chạm xuống dưới đạn bao nhiêu mét (cột thẳng đứng). Góc nhìn isometric: người chơi ngắm theo mặt phẳng ngang,
            /// nên đạn bay ở tầm tay vẫn phải trúng quái thấp (slime nhỏ cao ~0,5 m). 0 = chỉ quét hình cầu quanh đạn.
            /// </summary>
            public float ReachBelow;
        }

        [SerializeField] private LayerMask _obstacleLayers = 1 << PhysicsLayers.Environment;

        private readonly System.Collections.Generic.HashSet<Health> _hit = new();
        private LaunchSettings _s;
        private DamageInfo _damage;
        private IProjectileListener _listener;
        private Vector3 _origin, _direction;
        private float _travelled;
        private bool _flying;

        /// <summary>Đạn vừa được bắn thật (không phải bản dựng lại hình ảnh). Co-op: gửi cho máy khác.</summary>
        public static event System.Action<Projectile, Vector3, Vector3, LaunchSettings> Launched;

        /// <summary>Đạn chỉ để nhìn (dựng lại từ máy khác): bay và chạm tường nhưng không trúng ai.</summary>
        public bool IsCosmetic { get; private set; }

        public DamageInfo Damage => _damage;
        public Vector3 Direction => _direction;
        /// <summary>Đạn kết thúc vì chạm tường (Tên Tách cần pháp tuyến tường).</summary>
        public bool HitWall { get; private set; }
        public Vector3 WallNormal { get; private set; }

        public void Launch(Vector3 origin, Vector3 direction, in LaunchSettings settings, in DamageInfo damage, IProjectileListener listener)
        {
            direction.y = 0f;
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            _origin = origin;
            _s = settings;
            _damage = damage;
            _listener = listener;
            _travelled = 0f;
            _hit.Clear();
            HitWall = false;
            WallNormal = Vector3.zero;
            _flying = true;
            IsCosmetic = false;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(_direction));
            transform.localScale = Vector3.one * (settings.Scale > 0f ? settings.Scale : 1f);
            Launched?.Invoke(this, origin, _direction, settings);
        }

        /// <summary>Bay để nhìn: dựng lại đạn người chơi khác bắn (không mục tiêu, không sát thương).</summary>
        public void LaunchCosmetic(Vector3 origin, Vector3 direction, LaunchSettings settings)
        {
            settings.TargetMask = 0;
            settings.FarBonus = 0f;
            direction.y = 0f;
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            _origin = origin;
            _s = settings;
            _damage = default;
            _listener = null;
            _travelled = 0f;
            _hit.Clear();
            HitWall = false;
            WallNormal = Vector3.zero;
            _flying = true;
            IsCosmetic = true;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(_direction));
            transform.localScale = Vector3.one * (settings.Scale > 0f ? settings.Scale : 1f);
        }

        private void Update()
        {
            if (!_flying) return;
            float step = _s.Speed * Time.deltaTime;
            if (step <= 0f) return;

            bool hitWall = Physics.SphereCast(transform.position, _s.Radius * 0.5f, _direction, out RaycastHit wall, step, _obstacleLayers, QueryTriggerInteraction.Ignore);
            float move = hitWall ? wall.distance : step;
            transform.position += _direction * move;
            _travelled += move;

            Vector3 top = transform.position;
            int n = _s.ReachBelow > 0f
                ? Physics.OverlapCapsuleNonAlloc(top, top - Vector3.up * _s.ReachBelow, _s.Radius, s_hits, _s.TargetMask, QueryTriggerInteraction.Collide)
                : Physics.OverlapSphereNonAlloc(top, _s.Radius, s_hits, _s.TargetMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n && _flying; i++)
            {
                Collider col = s_hits[i];
                s_hits[i] = null;
                if (!col.TryGetComponent(out Hurtbox hb)) continue;
                Health h = hb.Health;
                if (h == null || h.IsDead || h.Team == _damage.SourceTeam || _hit.Contains(h)) continue;
                _hit.Add(h);

                DamageInfo info = _damage;
                info.Direction = _direction;
                info.HitPoint = transform.position;
                if (_s.FarBonus > 0f)
                {
                    Vector3 d = h.transform.position - _origin;
                    d.y = 0f;
                    if (d.magnitude > _s.FarRange) info.BonusPercent += _s.FarBonus;
                }
                DamageResult r = hb.ReceiveHit(info);
                _listener?.OnProjectileHit(this, hb, info, r);
                if (!_s.Pierce) End();
            }
            for (int i = n; i < s_hits.Length; i++) s_hits[i] = null;

            if (_flying && hitWall) { HitWall = true; WallNormal = wall.normal; }
            if (_flying && (hitWall || _travelled >= _s.Range)) End();
        }

        private void End()
        {
            if (!_flying) return;
            _flying = false;
            IProjectileListener l = _listener;
            _listener = null;
            l?.OnProjectileEnd(this, transform.position, _hit.Count > 0);
            PoolService.Release(gameObject);
        }

        void IPoolable.OnSpawned() { _flying = false; _hit.Clear(); IsCosmetic = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Launched = null;
        void IPoolable.OnDespawned() { _flying = false; _listener = null; }
    }
}
