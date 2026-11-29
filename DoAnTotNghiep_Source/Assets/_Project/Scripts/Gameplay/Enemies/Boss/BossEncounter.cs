using System;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>Boss vào trận: UI hiện thanh máu boss.</summary>
    public readonly struct BossEngaged : IEvent
    {
        public readonly Health Health;
        public readonly string Name;
        /// <summary>Ngưỡng máu đổi phase (0..1), có thể null.</summary>
        public readonly float[] PhaseThresholds;
        public BossEngaged(Health health, string name, float[] phaseThresholds = null) { Health = health; Name = name; PhaseThresholds = phaseThresholds; }
    }

    /// <summary>Boss bị hạ: UI ẩn thanh máu.</summary>
    public readonly struct BossDefeated : IEvent
    {
        public readonly Health Health;
        public BossDefeated(Health health) => Health = health;
    }

    /// <summary>
    /// Trận boss trong phòng Boss (thay cho đợt quái): người chơi vào phòng → khóa cửa, 1,2 s mở màn, boss xuất hiện;
    /// boss chết → 1,5 s sau mở cửa, phòng được dọn (hiện cổng xuống tầng + quả cầu thưởng).
    /// Boss được tạo sẵn (Instantiate) lúc ghép tầng, không phải giữa trận.
    /// </summary>
    public sealed class BossEncounter : MonoBehaviour, IRoomEncounter
    {
        [Tooltip("Prefab có component cài IBossController (SlimeKingBoss, CrystalSpiderBoss...).")]
        [SerializeField] private GameObject _bossPrefab;
        [SerializeField] private Transform _spawnPoint;
        [SerializeField] private float _introDelay = 1.2f;
        [SerializeField] private float _outroDelay = 1.5f;
        [Tooltip("Scene thử (không có RoomInstance): tự bắt đầu khi người chơi lại gần.")]
        [SerializeField] private bool _autoStart;
        [SerializeField] private float _autoStartRadius = 9f;
        private bool _configured;

        private GameObject[] _doors;
        private IBossController _boss;
        private float _activateAt = -1f, _completeAt = -1f;
        private bool _started;

        public bool IsCompleted { get; private set; }
        public IBossController Boss => _boss;
        public event Action Completed;

        public void Configure(GameObject[] doors, int seed)
        {
            _configured = true;
            _doors = doors;
            SetDoors(false);
            IsCompleted = false;
            _started = false;
            if (_boss == null && _bossPrefab != null)
            {
                Transform at = _spawnPoint != null ? _spawnPoint : transform;
                GameObject go = Instantiate(_bossPrefab, at.position, at.rotation, transform);
                _boss = go.GetComponent<IBossController>();
                if (_boss == null) Debug.LogError($"[BossEncounter] '{_bossPrefab.name}' không có IBossController.", this);
                go.SetActive(false);
            }
        }

        public void BeginEncounter()
        {
            if (_started || IsCompleted) return;
            _started = true;
            SetDoors(true);
            _activateAt = Time.time + _introDelay;
        }

        private void Start()
        {
            if (!_configured) Configure(null, 0);
        }

        private void Update()
        {
            if (_autoStart && !_started && !IsCompleted)
            {
                var players = CombatRegistry.Players;
                Vector3 c = _spawnPoint != null ? _spawnPoint.position : transform.position;
                for (int i = 0; i < players.Count; i++)
                    if (players[i] != null && (players[i].transform.position - c).sqrMagnitude <= _autoStartRadius * _autoStartRadius) { BeginEncounter(); break; }
            }
            if (_activateAt >= 0f && Time.time >= _activateAt)
            {
                _activateAt = -1f;
                if (_boss == null) { Finish(); return; }
                _boss.gameObject.SetActive(true);
                // Co-op (T18): máu boss theo số người (Master quyết định; máy khác nhận máu qua ảnh chụp phòng).
                if (NetGate.IsAuthority && EnemyScaling.PartySize > 1)
                    _boss.Health.SetMaxHealth(Mathf.RoundToInt(_boss.Health.Max * EnemyScaling.PartyHealthFactor(EnemyScaling.PartySize)), refill: true);
                _boss.Activate();
                _boss.Health.Died += OnBossDied;
                EventBus.Publish(new BossEngaged(_boss.Health, _boss.DisplayName, _boss.PhaseThresholds));
            }
            if (_completeAt >= 0f && Time.time >= _completeAt)
            {
                _completeAt = -1f;
                Finish();
            }
        }

        private void OnBossDied(Health h)
        {
            h.Died -= OnBossDied;
            EventBus.Publish(new BossDefeated(h));
            _completeAt = Time.time + _outroDelay;
        }

        private void Finish()
        {
            IsCompleted = true;
            SetDoors(false);
            if (_boss != null) _boss.gameObject.SetActive(false);
            Completed?.Invoke();
        }

        private void SetDoors(bool closed)
        {
            if (_doors == null) return;
            foreach (GameObject d in _doors) if (d != null) d.SetActive(closed);
        }
    }
}
