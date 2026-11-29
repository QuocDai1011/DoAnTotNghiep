using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Mẹ Đẻ Mốc (Support, GDD mục 5): đứng yên một chỗ, mỗi <see cref="_interval"/> giây phồng lên 0,8 s rồi đẻ
    /// <see cref="_perBirth"/> Slime Mốc quanh mình (lấy từ pool). Tối đa <see cref="_maxAlive"/> con đang sống (chốt 28/11/2026);
    /// con đăng ký vào cùng nhóm (WaveSpawner) nên phải giết hết cả con mới dọn xong phòng; mẹ chết thì con vẫn ở lại.
    /// Chỉ đẻ khi đã thấy người chơi (đang chiến đấu).
    /// </summary>
    [RequireComponent(typeof(EnemyBrain))]
    public sealed class MotherMoldBrood : MonoBehaviour
    {
        [SerializeField] private EnemyBrain _childPrefab;
        [SerializeField] private float _interval = 6f;
        [SerializeField] private float _firstDelay = 2f;
        [SerializeField] private int _perBirth = 2;
        [SerializeField] private int _maxAlive = 4;
        [SerializeField] private float _windup = 0.8f;
        [SerializeField] private float _childSpawnDuration = 0.5f;

        private readonly List<EnemyBrain> _children = new();
        private EnemyBrain _brain;
        private float _nextAt = -1f, _windupStart = -1f;

        public EnemyBrain ChildPrefab => _childPrefab;
        public int MaxAlive => _maxAlive;
        public int Births { get; private set; }

        public int AliveChildren
        {
            get
            {
                _children.RemoveAll(c => c == null || !c.isActiveAndEnabled || c.IsDead);
                return _children.Count;
            }
        }

        private void Awake() => _brain = GetComponent<EnemyBrain>();

        private void OnEnable()
        {
            _nextAt = -1f;
            _windupStart = -1f;
            _children.Clear();
        }

        private void Update()
        {
            if (_brain.IsDead || _brain.IsSpawning || _childPrefab == null) { _windupStart = -1f; return; }
            if (_brain.IsPuppet || !_brain.HasTarget) return; // co-op: Master đẻ con, ảnh chụp gửi về
            float now = Time.time;
            if (_nextAt < 0f) _nextAt = now + _firstDelay;

            if (_windupStart >= 0f)
            {
                float t = Mathf.Clamp01((now - _windupStart) / _windup);
                if (_brain.Visual != null) _brain.Visual.SetTelegraph(t);
                if (t < 1f) return;
                if (_brain.Visual != null) _brain.Visual.SetTelegraph(0f);
                _windupStart = -1f;
                GiveBirth();
                _nextAt = now + _interval;
                return;
            }
            if (now >= _nextAt && AliveChildren < _maxAlive) _windupStart = now;
        }

        private void GiveBirth()
        {
            int count = Mathf.Min(_perBirth, _maxAlive - AliveChildren);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 pos = transform.position + dir * 1.6f;
                if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) pos = hit.position;
                else pos = transform.position;
                GameObject go = PoolService.Spawn(_childPrefab.gameObject, pos, Quaternion.LookRotation(dir));
                if (!go.TryGetComponent(out EnemyBrain child)) continue;
                child.Restart(_childSpawnDuration);
                _brain.Group?.Register(child);
                _children.Add(child);
                Births++;
            }
        }

        private void OnDisable()
        {
            if (_brain != null && _brain.Visual != null) _brain.Visual.SetTelegraph(0f);
        }
    }
}
