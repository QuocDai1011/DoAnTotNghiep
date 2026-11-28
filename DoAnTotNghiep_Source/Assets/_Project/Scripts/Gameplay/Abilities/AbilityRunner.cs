using System;
using System.Collections;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities
{
    /// <summary>
    /// Đòn thường của lớp (chuỗi chém, bắn tên, tia đom đóm). Là component chạy mỗi khung hình vì bấm/giữ liên tục;
    /// AbilityRunner chỉ chặn nó khi đang chạy kỹ năng khác.
    /// </summary>
    public interface IPrimaryAttack
    {
        bool IsAttacking { get; }
        void CancelAttack();
        /// <summary>AbilityRunner tắt/bật đòn thường (đang giơ khiên, đang gồng...).</summary>
        bool Suppressed { get; set; }
    }

    /// <summary>
    /// Giữ 4 ô hành động của nhân vật (TDD mục 4): ô 0 là đòn thường (component <see cref="IPrimaryAttack"/>),
    /// ô 1–3 là <see cref="AbilityDefinition"/> (chuột phải, Space, Q).
    /// Xử lý: hồi chiêu nhiều lượt (<see cref="ChargeCooldown"/>), chi phí năng lượng,
    /// hàng chờ nhập 0,15 s (bấm sớm trong lúc đang bận vẫn được tính), kỹ năng Space hủy mọi thứ đang chạy.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10)] // trước PlayerController: lướt bắt đầu ngay trong khung hình bấm nút
    public sealed class AbilityRunner : MonoBehaviour
    {
        public const int SlotCount = 4;

        [SerializeField, Min(0f)] private float _inputBuffer = 0.15f;
        [SerializeField] private AbilityDefinition[] _abilities = new AbilityDefinition[SlotCount];

        private readonly ChargeCooldown[] _cooldowns = new ChargeCooldown[SlotCount];
        private readonly float[] _bufferedUntil = new float[SlotCount];
        private IPrimaryAttack _primary;
        private Coroutine _running;
        private AbilityDefinition _runningAbility;

        public AbilityContext Context { get; private set; }

        private float _cooldownMultiplier = 1f;

        /// <summary>Hệ số hồi chiêu (Nhẫn Hào Quang: 0,7). Áp dụng ngay cho mọi ô.</summary>
        public float CooldownMultiplier
        {
            get => _cooldownMultiplier;
            set
            {
                _cooldownMultiplier = Mathf.Clamp(value, 0.1f, 1f);
                for (int i = 0; i < SlotCount; i++)
                {
                    AbilityDefinition a = Get((AbilitySlot)i);
                    if (_cooldowns[i] != null && a != null) _cooldowns[i].Cooldown = a.Cooldown * _cooldownMultiplier;
                }
            }
        }
        public AbilityDefinition Running => _runningAbility;
        public bool IsBusy => _runningAbility != null;
        public IPrimaryAttack Primary => _primary;

        public event Action<AbilityDefinition> AbilityStarted;
        public event Action<AbilityDefinition> AbilityEnded;

        public static PlayerButtons ButtonOf(AbilitySlot slot) => slot switch
        {
            AbilitySlot.Primary => PlayerButtons.Attack,
            AbilitySlot.Secondary => PlayerButtons.Skill,
            AbilitySlot.Dash => PlayerButtons.Dash,
            _ => PlayerButtons.Special,
        };

        private void Awake()
        {
            Context = new AbilityContext(this);
            RebuildCooldowns();
        }

        /// <summary>Gán bộ kỹ năng mới (đổi lớp). Hủy kỹ năng đang chạy, làm đầy hồi chiêu.</summary>
        public void SetLoadout(IPrimaryAttack primary, AbilityDefinition secondary, AbilityDefinition dash, AbilityDefinition special)
        {
            CancelRunning();
            if (_primary != null) _primary.Suppressed = false;
            _primary = primary;
            _abilities = new AbilityDefinition[SlotCount];
            _abilities[(int)AbilitySlot.Secondary] = secondary;
            _abilities[(int)AbilitySlot.Dash] = dash;
            _abilities[(int)AbilitySlot.Special] = special;
            RebuildCooldowns();
        }

        public AbilityDefinition Get(AbilitySlot slot) => _abilities != null && (int)slot < _abilities.Length ? _abilities[(int)slot] : null;
        public ChargeCooldown CooldownOf(AbilitySlot slot) => _cooldowns[(int)slot];

        /// <summary>Thợ Rèn (T14): +1 lượt cho kỹ năng Space.</summary>
        public void SetMaxCharges(AbilitySlot slot, int charges) => _cooldowns[(int)slot]?.SetMaxCharges(charges);

        private void RebuildCooldowns()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                AbilityDefinition a = _abilities != null && i < _abilities.Length ? _abilities[i] : null;
                _cooldowns[i] = a != null ? new ChargeCooldown(a.Cooldown * _cooldownMultiplier, a.Charges) : null;
                _bufferedUntil[i] = -1f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < SlotCount; i++) _cooldowns[i]?.Tick(dt);

            PlayerInputData input = Context.Input;
            float now = Time.time;
            for (int i = 1; i < SlotCount; i++)
                if (input.IsPressed(ButtonOf((AbilitySlot)i))) _bufferedUntil[i] = now + _inputBuffer;

            // Space ưu tiên trước (hủy được kỹ năng khác), rồi tới Q, rồi chuột phải.
            TryBuffered(AbilitySlot.Dash, now);
            TryBuffered(AbilitySlot.Special, now);
            TryBuffered(AbilitySlot.Secondary, now);

            if (_primary != null) _primary.Suppressed = _runningAbility != null && _runningAbility.BlocksPrimary;
        }

        private void TryBuffered(AbilitySlot slot, float now)
        {
            int i = (int)slot;
            if (_bufferedUntil[i] < now) return;
            if (TryActivate(slot)) _bufferedUntil[i] = -1f;
        }

        /// <summary>Thử kích hoạt kỹ năng ở ô <paramref name="slot"/> (cũng dùng cho test, AI đồng đội...).</summary>
        public bool TryActivate(AbilitySlot slot)
        {
            AbilityDefinition a = Get(slot);
            ChargeCooldown cd = _cooldowns[(int)slot];
            if (a == null || cd == null || !cd.IsReady) return false;
            if (Context.Health != null && Context.Health.IsDead) return false;
            if (_runningAbility != null && !a.IsDash) return false; // đang bận: chờ trong hàng đợi
            if (Context.Energy != null && !Context.Energy.Has(a.EnergyCost)) return false;
            if (!a.CanActivate(Context)) return false;

            if (_runningAbility != null) CancelRunning();            // Space hủy kỹ năng đang chạy
            if (a.IsDash || a.BlocksPrimary) _primary?.CancelAttack();  // và đòn đang ra
            if (Context.Energy != null) Context.Energy.TrySpend(a.EnergyCost);
            if (!a.CooldownAfterEnd) cd.TryConsume();
            if (a.IsDash && Context.Invulnerability != null) Context.Invulnerability.Grant(a.InvulnerableTime);

            _runningAbility = a;
            Context.NotifyStarted(a);
            AbilityStarted?.Invoke(a);
            _running = StartCoroutine(Run(a, cd));
            return true;
        }

        private IEnumerator Run(AbilityDefinition a, ChargeCooldown cd)
        {
            yield return a.Execute(Context);
            if (a.CooldownAfterEnd && a.ShouldStartCooldown(Context)) cd.TryConsume();
            Finish(a);
        }

        private void Finish(AbilityDefinition a)
        {
            if (_runningAbility != a) return;
            _runningAbility = null;
            _running = null;
            AbilityEnded?.Invoke(a);
        }

        /// <summary>Hủy kỹ năng đang chạy (lướt, chết, đổi lớp).</summary>
        public void CancelRunning()
        {
            if (_runningAbility == null) return;
            AbilityDefinition a = _runningAbility;
            if (_running != null) StopCoroutine(_running);
            a.OnCancelled(Context);
            ChargeCooldown cd = _cooldowns[(int)a.Slot];
            if (a.CooldownAfterEnd && cd != null && a.ShouldStartCooldown(Context)) cd.TryConsume();
            Finish(a);
        }

        private void OnDisable() => CancelRunning();
    }
}
