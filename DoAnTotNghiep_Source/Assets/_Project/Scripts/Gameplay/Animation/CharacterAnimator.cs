using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Player.Attacks;
using UnityEngine;

namespace MushroomHollow.Gameplay.Animation
{
    /// <summary>Loại "cue" hoạt ảnh gửi qua mạng để bản sao nhân vật ở máy khác diễn lại (co-op T17).</summary>
    public enum AnimCueKind : byte { None = 0, Swing = 1, Dash = 2, Action = 3, BlockOn = 4, BlockOff = 5, Locomotion = 6 }

    /// <summary>
    /// Cầu nối gameplay → Animator (tầng Trình bày). Logic chiến đấu KHÔNG phụ thuộc animation:
    /// thời điểm gây sát thương do <see cref="SwordCombo"/> quyết định, animation chỉ được kéo giãn
    /// cho khớp thời lượng nhát đánh. Nhờ vậy đổi model (KayKit → nhân vật nấm) không phải sửa logic.
    ///
    /// Animator Controller cần các state: Locomotion (blend theo Speed), Dash, Attack1..3, Hit, Death, Revive
    /// và tham số Speed, AttackSpeed, ActionSpeed. Tạo bằng menu Mushroom Hollow/Animation/Build Character Controller.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");
        private static readonly int ActionSpeedId = Animator.StringToHash("ActionSpeed");

        private static readonly int LocomotionState = Animator.StringToHash("Locomotion");
        private static readonly int DashState = Animator.StringToHash("Dash");
        private static readonly int HitState = Animator.StringToHash("Hit");
        private static readonly int DeathState = Animator.StringToHash("Death");
        private static readonly int ReviveState = Animator.StringToHash("Revive");
        private static readonly int[] AttackStates =
        {
            Animator.StringToHash("Attack1"), Animator.StringToHash("Attack2"), Animator.StringToHash("Attack3"),
        };

        [SerializeField] private Animator _animator;
        [Tooltip("Tên clip của từng nhát (để tính tốc độ phát cho khớp thời lượng nhát đánh).")]
        [SerializeField] private string[] _attackClips =
        {
            "Melee_1H_Attack_Slice_Horizontal", "Melee_1H_Attack_Slice_Diagonal", "Melee_1H_Attack_Chop",
        };
        [Tooltip("Tốc độ chạy ứng với Speed = 1 khi không có PlayerController (quái).")]
        [SerializeField] private float _referenceSpeed = 5f;
        [SerializeField] private float _speedDampTime = 0.06f;
        [SerializeField] private float _crossFade = 0.06f;
        [SerializeField] private float _dashPlaybackSpeed = 2f;
        [SerializeField] private float _hitPlaybackSpeed = 1.5f;

        private readonly Dictionary<string, float> _clipLengths = new();
        private PlayerController _player;
        private SwordCombo _combo;
        private Health _health;
        private Vector3 _lastPosition;
        private bool _blocking;

        public Animator Animator => _animator;

        /// <summary>Có hoạt ảnh hành động mới (nhát đánh, lướt, kỹ năng, khiên): mạng gửi đi (kind, tham số, thời lượng).</summary>
        public event System.Action<AnimCueKind, int, float> Cue;

        /// <summary>Diễn lại cue nhận từ mạng (bản sao nhân vật không có PlayerController / SwordCombo).</summary>
        public void ApplyCue(AnimCueKind kind, int arg, float duration)
        {
            switch (kind)
            {
                case AnimCueKind.Swing: OnSwingStarted(arg, duration); break;
                case AnimCueKind.Dash: OnDashStarted(); break;
                case AnimCueKind.Action:
                    if (arg >= 0 && arg < ActionStates.Length) PlayAction(ActionStates[arg].state, duration, ActionStates[arg].hold);
                    break;
                case AnimCueKind.BlockOn: SetBlocking(true); break;
                case AnimCueKind.BlockOff: SetBlocking(false); break;
                case AnimCueKind.Locomotion: ReturnToLocomotion(); break;
            }
        }

        /// <summary>
        /// State hành động của kỹ năng → clip KayKit (CharacterAnimatorBuilder dùng chung bảng này để tạo state).
        /// Clip "giữ" (Block, BowDraw) không tự quay về Locomotion.
        /// </summary>
        public static readonly (string state, string clip, bool hold)[] ActionStates =
        {
            ("Block", "Melee_Blocking", true),
            ("Slam", "Melee_1H_Attack_Jump_Chop", false),
            ("Shoot", "Ranged_Bow_Release", false),
            ("ShootUp", "Ranged_Bow_Release_Up", false),
            ("BowDraw", "Ranged_Bow_Draw", true),
            ("Cast", "Ranged_Magic_Shoot", false),
            ("Raise", "Ranged_Magic_Raise", false),
            ("DodgeBack", "Dodge_Backward", false),
        };

        private void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            _player = GetComponent<PlayerController>();
            _combo = GetComponent<SwordCombo>();
            _health = GetComponent<Health>();
            _lastPosition = transform.position;
            CacheClipLengths();
        }

        /// <summary>Đổi Animator (đổi lớp → đổi model).</summary>
        public void SetAnimator(Animator animator)
        {
            _animator = animator;
            _blocking = false;
            CacheClipLengths();
        }

        private void CacheClipLengths()
        {
            _clipLengths.Clear();
            if (_animator != null && _animator.runtimeAnimatorController != null)
                foreach (AnimationClip clip in _animator.runtimeAnimatorController.animationClips)
                    _clipLengths[clip.name] = clip.length;
        }

        /// <summary>Phát state hành động của kỹ năng, kéo giãn cho vừa <paramref name="duration"/> giây.</summary>
        public void PlayAction(string state, float duration, bool hold = false)
        {
            if (_animator == null) return;
            int hash = Animator.StringToHash(state);
            if (!_animator.HasState(0, hash)) return;
            float speed = 1f;
            foreach (var a in ActionStates)
                if (a.state == state && _clipLengths.TryGetValue(a.clip, out float len)) { speed = len / Mathf.Max(0.05f, duration); break; }
            _animator.SetFloat(ActionSpeedId, Mathf.Clamp(speed, 0.2f, 4f));
            _animator.CrossFadeInFixedTime(hash, 0.05f, 0, 0f);
            if (Cue != null) for (int i = 0; i < ActionStates.Length; i++) if (ActionStates[i].state == state) { Cue(AnimCueKind.Action, i, duration); break; }
        }

        /// <summary>Giơ / hạ khiên.</summary>
        public void SetBlocking(bool on)
        {
            if (_animator == null || _blocking == on) { _blocking = on; return; }
            _blocking = on;
            Cue?.Invoke(on ? AnimCueKind.BlockOn : AnimCueKind.BlockOff, 0, 0f);
            if (on) { _animator.SetFloat(ActionSpeedId, 1f); _animator.CrossFadeInFixedTime(Animator.StringToHash("Block"), 0.06f); }
            else ReturnToLocomotion();
        }

        /// <summary>Hồn ma: đứng dậy đi lại dù Health vẫn ở trạng thái chết.</summary>
        public void PlayGhost()
        {
            if (_animator == null) return;
            _animator.SetFloat(ActionSpeedId, 1f);
            _animator.CrossFadeInFixedTime(LocomotionState, _crossFade);
        }

        public void ReturnToLocomotion()
        {
            if (_animator == null || (_health != null && _health.IsDead)) return;
            _animator.CrossFadeInFixedTime(LocomotionState, _crossFade);
            Cue?.Invoke(AnimCueKind.Locomotion, 0, 0f);
        }

        private void OnEnable()
        {
            if (_combo != null) { _combo.SwingStarted += OnSwingStarted; _combo.Cancelled += OnAttackCancelled; }
            if (_player != null) _player.DashStarted += OnDashStarted;
            if (_health != null) { _health.Damaged += OnDamaged; _health.Died += OnDied; _health.Revived += OnRevived; }
        }

        private void OnDisable()
        {
            if (_combo != null) { _combo.SwingStarted -= OnSwingStarted; _combo.Cancelled -= OnAttackCancelled; }
            if (_player != null) _player.DashStarted -= OnDashStarted;
            if (_health != null) { _health.Damaged -= OnDamaged; _health.Died -= OnDied; _health.Revived -= OnRevived; }
        }

        private void Update()
        {
            if (_animator == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed01;
            if (_player != null)
            {
                Vector3 v = _player.Velocity;
                speed01 = new Vector2(v.x, v.z).magnitude / Mathf.Max(0.01f, _player.MoveSpeed);
            }
            else
            {
                Vector3 d = transform.position - _lastPosition;
                speed01 = new Vector2(d.x, d.z).magnitude / dt / Mathf.Max(0.01f, _referenceSpeed);
            }
            _lastPosition = transform.position;
            _animator.SetFloat(SpeedId, Mathf.Clamp01(speed01), _speedDampTime, dt);
        }

        private void OnSwingStarted(int step, float duration)
        {
            if (_animator == null) return;
            if (step < 0 || step >= AttackStates.Length) return;
            float clipLength = step < _attackClips.Length && _clipLengths.TryGetValue(_attackClips[step], out float len) ? len : duration;
            _animator.SetFloat(AttackSpeedId, clipLength / Mathf.Max(0.05f, duration));
            _animator.CrossFadeInFixedTime(AttackStates[step], 0.04f, 0, 0f);
            Cue?.Invoke(AnimCueKind.Swing, step, duration);
        }

        private void OnAttackCancelled()
        {
            if (_animator == null || (_health != null && _health.IsDead)) return;
            // Hủy vì lướt thì OnDashStarted sẽ phát Dash ngay sau; còn lại quay về chạy/đứng.
            if (_player == null || !_player.IsDashing) _animator.CrossFadeInFixedTime(LocomotionState, _crossFade);
        }

        private void OnDashStarted()
        {
            if (_animator == null) return;
            _animator.SetFloat(ActionSpeedId, _dashPlaybackSpeed);
            _animator.CrossFadeInFixedTime(DashState, 0.03f, 0, 0f);
            Cue?.Invoke(AnimCueKind.Dash, 0, 0f);
        }

        private void OnDamaged(Health health, in DamageInfo info, in DamageResult result)
        {
            if (_animator == null) return;
            if (result.Killed || result.Amount <= 0 || info.Has(DamageFlags.NoHitReaction)) return;
            if (_combo != null && _combo.IsAttacking) return;   // không cắt ngang đòn đang ra
            if (_player != null && _player.IsDashing) return;
            if (_blocking) return; // đang giơ khiên: giữ tư thế đỡ
            _animator.SetFloat(ActionSpeedId, _hitPlaybackSpeed);
            _animator.CrossFadeInFixedTime(HitState, 0.03f, 0, 0f);
        }

        private void OnDied(Health _)
        {
            if (_animator != null) _animator.CrossFadeInFixedTime(DeathState, 0.08f);
        }

        private void OnRevived(Health _)
        {
            if (_animator == null) return;
            _animator.SetFloat(ActionSpeedId, 1.5f);
            int state = _animator.HasState(0, ReviveState) ? ReviveState : LocomotionState;
            _animator.CrossFadeInFixedTime(state, 0.05f, 0, 0f);
        }
    }
}
