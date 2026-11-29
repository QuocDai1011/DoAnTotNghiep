using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies.Attacks
{
    /// <summary>
    /// Đòn của Cung Thủ Rễ (Ranged, GDD mục 5): chui xuống đất (không bị đánh), đi ngầm tới một điểm khác cách mục tiêu
    /// <see cref="_emergeMin"/>–<see cref="_emergeMax"/> m có tầm nhìn thẳng, vòng đất báo trước chỗ trồi lên,
    /// trồi lên, giương cung 0,5 s rồi bắn loạt <see cref="_arrows"/> mũi tỏa quạt.
    /// </summary>
    public sealed class RootArcherAttack : EnemyAttack
    {
        private enum Phase { None, Burrow, Underground, Emerge, Aim, Recover }

        [SerializeField] private EnemyProjectile _arrowPrefab;
        [SerializeField] private GameObject _markerPrefab;
        [SerializeField] private Transform _muzzle;
        [SerializeField] private float _burrowTime = 0.45f;
        [SerializeField] private float _undergroundTime = 0.7f;
        [SerializeField] private float _emergeTime = 0.5f;
        [SerializeField] private float _aimTime = 0.5f;
        [SerializeField] private float _recover = 0.4f;
        [SerializeField] private float _emergeMin = 5.5f;
        [SerializeField] private float _emergeMax = 8.5f;
        [SerializeField] private int _arrows = 3;
        [SerializeField] private float _spread = 14f;
        [SerializeField] private float _arrowSpeed = 13f;
        [SerializeField] private float _arrowRange = 14f;

        private Phase _phase;
        private float _timer;
        private Vector3 _emergeAt;
        private NavMeshAgent _agent;
        private EnemyVisual _visual;
        private Collider[] _hurtboxes;
        private GroundTelegraph _marker;

        public bool IsUnderground => _phase == Phase.Underground || _phase == Phase.Burrow && _timer >= _burrowTime * 0.6f;
        public int Volleys { get; private set; }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _visual = GetComponentInChildren<EnemyVisual>();
            var hb = GetComponentsInChildren<Hurtbox>(true);
            _hurtboxes = new Collider[hb.Length];
            for (int i = 0; i < hb.Length; i++) _hurtboxes[i] = hb[i].GetComponent<Collider>();
            if (_arrowPrefab != null) PoolService.Prewarm(_arrowPrefab.gameObject, _arrows);
        }

        protected override void OnBegin()
        {
            _phase = Phase.Burrow;
            _timer = 0f;
        }

        protected override void OnCancel() => Cleanup();

        private void Update()
        {
            if (_phase == Phase.None) return;
            _timer += Time.deltaTime;
            switch (_phase)
            {
                case Phase.Burrow:
                    Sink(Mathf.Clamp01(_timer / _burrowTime));
                    if (_timer < _burrowTime) return;
                    SetHurtboxes(false);
                    _emergeAt = PickEmergePoint();
                    _marker = GroundTelegraph.Spawn(_markerPrefab, _emergeAt, 0.9f);
                    Next(Phase.Underground);
                    return;
                case Phase.Underground:
                    if (_marker != null) _marker.Show(_emergeAt, 0.9f, _timer / (_undergroundTime + _emergeTime));
                    if (_timer < _undergroundTime) return;
                    if (_agent != null && _agent.isOnNavMesh) _agent.Warp(_emergeAt); else transform.position = _emergeAt;
                    FaceTarget();
                    Next(Phase.Emerge);
                    return;
                case Phase.Emerge:
                    Sink(1f - Mathf.Clamp01(_timer / _emergeTime));
                    if (_marker != null) _marker.Show(_emergeAt, 0.9f, (_undergroundTime + _timer) / (_undergroundTime + _emergeTime));
                    if (_timer < _emergeTime) return;
                    HideMarker();
                    SetHurtboxes(true);
                    Next(Phase.Aim);
                    return;
                case Phase.Aim:
                    FaceTarget();
                    if (_visual != null) _visual.SetTelegraph(Mathf.Clamp01(_timer / _aimTime));
                    if (_timer < _aimTime) return;
                    if (_visual != null) _visual.SetTelegraph(0f);
                    Fire();
                    Next(Phase.Recover);
                    return;
                case Phase.Recover:
                    if (_timer >= _recover) { _phase = Phase.None; Finish(); }
                    return;
            }
        }

        private void Next(Phase p)
        {
            _phase = p;
            _timer = 0f;
        }

        private void Fire()
        {
            Volleys++;
            if (_arrowPrefab == null) return;
            Vector3 baseDir = FlatDirectionToTarget();
            DamageInfo d = MakeDamage(3f);
            for (int i = 0; i < _arrows; i++)
            {
                float a = _arrows == 1 ? 0f : Mathf.Lerp(-_spread, _spread, i / (float)(_arrows - 1));
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * baseDir;
                Vector3 origin = _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 1.1f + dir * 0.5f;
                EnemyProjectile p = PoolService.Spawn(_arrowPrefab, origin, Quaternion.LookRotation(dir));
                p.Launch(dir, _arrowSpeed, _arrowRange, transform.position.y, d);
            }
        }

        /// <summary>Điểm trồi lên: trên NavMesh, cách mục tiêu 5,5–8,5 m, nhìn thẳng tới mục tiêu được. Thử 16 lần, không được thì trồi tại chỗ.</summary>
        private Vector3 PickEmergePoint()
        {
            if (Target == null) return transform.position;
            Vector3 t = Target.transform.position;
            for (int i = 0; i < 16; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(_emergeMin, _emergeMax);
                Vector3 p = t + new Vector3(r.x, 0f, r.y);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) continue;
                if (NavMesh.Raycast(hit.position, t, out _, NavMesh.AllAreas)) continue; // bị tường che
                return hit.position;
            }
            return transform.position;
        }

        private void Sink(float t01)
        {
            if (_visual != null) _visual.SetSink(t01);
        }

        private void FaceTarget()
        {
            Vector3 d = FlatDirectionToTarget();
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }

        private void SetHurtboxes(bool on)
        {
            foreach (Collider c in _hurtboxes) if (c != null) c.enabled = on;
        }

        private void HideMarker()
        {
            if (_marker != null) _marker.Hide();
            _marker = null;
        }

        private void Cleanup()
        {
            bool wasHidden = _phase == Phase.Underground || _phase == Phase.Emerge || _phase == Phase.Burrow;
            _phase = Phase.None;
            HideMarker();
            if (_visual != null) { _visual.SetTelegraph(0f); _visual.SetSink(0f); }
            if (wasHidden && Brain != null && !Brain.IsDead) SetHurtboxes(true);
        }

        private void OnDisable() => Cleanup();
    }
}
