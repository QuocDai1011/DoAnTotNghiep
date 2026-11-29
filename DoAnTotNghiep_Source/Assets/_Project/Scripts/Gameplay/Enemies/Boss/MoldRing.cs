using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Vòng mốc thu nhỏ phòng (Trái Tim Mốc phase 3): vành mốc phủ từ bán kính <see cref="Radius"/> ra tới mép phòng,
    /// co dần từ <c>startRadius</c> về <c>endRadius</c>. Người chơi đứng ngoài vòng (trên mốc) mất máu mỗi <see cref="_tickInterval"/> giây.
    /// Lưới vành khuyên dựng lại bằng code khi bán kính đổi.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class MoldRing : MonoBehaviour
    {
        private const int Segments = 64;

        [SerializeField] private float _outerRadius = 16f;
        [SerializeField] private float _tickInterval = 0.5f;

        private readonly Dictionary<Health, float> _nextHit = new();
        private Mesh _mesh;
        private Vector3[] _verts;
        private DamageInfo _damage;
        private float _start, _end, _duration, _age;
        private bool _active;

        public float Radius { get; private set; }
        public bool IsActive => _active;

        private void Awake()
        {
            _mesh = new Mesh { name = "MoldRing" };
            _mesh.MarkDynamic();
            _verts = new Vector3[Segments * 2];
            var tris = new int[Segments * 6];
            for (int i = 0; i < Segments; i++)
            {
                int n = (i + 1) % Segments, k = i * 6;
                tris[k] = i * 2; tris[k + 1] = n * 2; tris[k + 2] = i * 2 + 1;
                tris[k + 3] = i * 2 + 1; tris[k + 4] = n * 2; tris[k + 5] = n * 2 + 1;
            }
            _mesh.vertices = _verts;
            _mesh.triangles = tris;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var r = GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Begin(Vector3 center, float startRadius, float endRadius, float shrinkTime, in DamageInfo damage)
        {
            transform.position = center + Vector3.up * 0.04f;
            _start = startRadius;
            _end = endRadius;
            _duration = Mathf.Max(0.1f, shrinkTime);
            _damage = damage;
            _age = 0f;
            _active = true;
            _nextHit.Clear();
            gameObject.SetActive(true);
            SetRadius(startRadius);
        }

        public void Stop()
        {
            _active = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_active) return;
            _age += Time.deltaTime;
            SetRadius(Mathf.Lerp(_start, _end, Mathf.SmoothStep(0f, 1f, _age / _duration)));

            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead || !IsOutside(p.transform.position)) continue;
                if (_nextHit.TryGetValue(p, out float next) && Time.time < next) continue;
                _nextHit[p] = Time.time + _tickInterval;
                Hurtbox hb = p.GetComponentInChildren<Hurtbox>();
                if (hb == null) continue;
                DamageInfo info = _damage;
                Vector3 d = transform.position - p.transform.position;
                d.y = 0f;
                info.Direction = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward; // đẩy về phía tâm
                info.HitPoint = p.transform.position + Vector3.up;
                hb.ReceiveHit(info);
            }
        }

        public bool IsOutside(Vector3 world)
        {
            Vector3 d = world - transform.position;
            d.y = 0f;
            return d.magnitude > Radius;
        }

        private void SetRadius(float r)
        {
            Radius = r;
            if (_mesh == null) return;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                _verts[i * 2] = dir * r;
                _verts[i * 2 + 1] = dir * _outerRadius;
            }
            _mesh.vertices = _verts;
            _mesh.RecalculateBounds();
        }
    }
}
