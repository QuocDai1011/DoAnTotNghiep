using MushroomHollow.Core;
using MushroomHollow.Gameplay.Animation;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Village;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    public enum LifeState : byte { Alive = 0, Downed = 1, Ghost = 2 }

    /// <summary>
    /// Luật Gục / cứu / hồn ma khi chơi co-op (Lộ trình T18, quyết định 11):
    /// hết máu → Gục 15 s (nằm yên, quái bỏ qua); đồng đội giữ E 3 s thì đứng dậy với 30% máu;
    /// hết giờ → Hồn ma (đi lại tự do, không đánh, quái không nhắm), hồi sinh khi đội dọn xong một phòng.
    /// Chơi đơn (không trong nhóm) không làm gì: chết là thua như cũ.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class CoopLife : MonoBehaviour
    {
        /// <summary>Thời gian Gục chờ cứu (15 s theo Lộ trình; test được rút ngắn).</summary>
        public static float DownedDuration { get; set; } = 15f;
        public const float ReviveHoldTime = 3f;
        public const float ReviveHealth = 0.3f;

        private Health _health;
        private PlayerController _controller;
        private CharacterAnimator _animator;
        private GhostLook _look;
        private float _downedUntil;

        public LifeState State { get; private set; } = LifeState.Alive;
        public float DownedRemaining => State == LifeState.Downed ? Mathf.Max(0f, _downedUntil - Time.time) : 0f;

        public event System.Action<CoopLife> StateChanged;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _controller = GetComponent<PlayerController>();
            _animator = GetComponent<CharacterAnimator>();
            _look = GetComponent<GhostLook>();
            if (_look == null) _look = gameObject.AddComponent<GhostLook>();
        }

        private void OnEnable()
        {
            _health.Died += OnDied;
            _health.Revived += OnRevived;
            EventBus.Subscribe<RoomCleared>(OnRoomCleared);
        }

        private void OnDisable()
        {
            _health.Died -= OnDied;
            _health.Revived -= OnRevived;
            EventBus.Unsubscribe<RoomCleared>(OnRoomCleared);
        }

        private void OnDied(Health _)
        {
            if (!PartySession.Active) return;
            _downedUntil = Time.time + DownedDuration;
            SetState(LifeState.Downed);
        }

        private void OnRevived(Health _)
        {
            if (_controller != null) _controller.GhostMode = false;
            _look.Clear();
            SetState(LifeState.Alive);
        }

        private void OnRoomCleared(RoomCleared _)
        {
            if (State == LifeState.Ghost) Revive(); // hồn ma hồi sinh khi đội dọn xong phòng
        }

        private void Update()
        {
            switch (State)
            {
                case LifeState.Downed:
                    if (Time.time >= _downedUntil) { BecomeGhost(); break; }
                    InteractPrompt.Request($"Đang gục · còn {Mathf.CeilToInt(DownedRemaining)} s · đồng đội giữ E {ReviveHoldTime:0} s để cứu", 50);
                    break;
                case LifeState.Ghost:
                    InteractPrompt.Request("Hồn ma · đi theo đồng đội, hồi sinh khi đội dọn xong phòng", 50);
                    break;
            }
        }

        private void BecomeGhost()
        {
            if (_controller != null) _controller.GhostMode = true;
            if (_animator != null) _animator.PlayGhost();
            GameDatabase db = GameDatabase.Instance;
            _look.Apply(db != null ? db.GhostMaterial : null);
            SetState(LifeState.Ghost);
        }

        /// <summary>Đứng dậy với 30% máu (được cứu, hoặc hồn ma khi đội dọn phòng).</summary>
        public void Revive()
        {
            if (State == LifeState.Alive || !_health.IsDead) return;
            _health.Revive(ReviveHealth);
        }

        /// <summary>Rời nhóm / hết run: bỏ trạng thái co-op.</summary>
        public void ResetState()
        {
            if (_controller != null) _controller.GhostMode = false;
            _look.Clear();
            SetState(LifeState.Alive);
        }

        private void SetState(LifeState s)
        {
            if (State == s) return;
            State = s;
            StateChanged?.Invoke(this);
        }
    }
}
