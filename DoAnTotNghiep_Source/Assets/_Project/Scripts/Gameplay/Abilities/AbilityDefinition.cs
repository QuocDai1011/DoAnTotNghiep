using System.Collections;
using MushroomHollow.Data;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities
{
    /// <summary>4 ô hành động (GDD mục 9): chuột trái, chuột phải, Space, Q.</summary>
    public enum AbilitySlot : byte
    {
        Primary = 0,
        Secondary = 1,
        Dash = 2,
        Special = 3,
    }

    /// <summary>
    /// Một kỹ năng (TDD mục 4): ScriptableObject chứa dữ liệu chung (hồi chiêu, chi phí, số lượt tích trữ)
    /// và cách thực thi (lớp con ghi đè <see cref="Execute"/>, một coroutine: gồng → đánh → hồi).
    /// SO không giữ trạng thái theo từng nhân vật: mọi trạng thái nằm trong <see cref="AbilityContext"/>
    /// hoặc biến cục bộ của coroutine, nên 4 người chơi dùng chung một asset được.
    /// TDD tách AbilityDefinition / AbilityBehaviour; ở đây gộp thành một cây kế thừa SO cho gọn.
    /// </summary>
    public abstract class AbilityDefinition : DefinitionBase
    {
        [Header("Chung")]
        [SerializeField] private string _nameKey;
        [SerializeField] private string _displayName;
        [SerializeField] private AbilitySlot _slot = AbilitySlot.Secondary;
        [SerializeField, Min(0f)] private float _cooldown = 4f;
        [Tooltip("Số lượt tích trữ (Thợ Rèn: +1 lượt cho kỹ năng Space).")]
        [SerializeField, Min(1)] private int _charges = 1;
        [Tooltip("Chi phí năng lượng (Nộ / Tập Trung / Mana).")]
        [SerializeField, Min(0f)] private float _energyCost;
        [Tooltip("Hồi chiêu bắt đầu khi kỹ năng KẾT THÚC thay vì khi bắt đầu (ví dụ: khiên).")]
        [SerializeField] private bool _cooldownAfterEnd;
        [Tooltip("Trong lúc chạy kỹ năng thì không đánh thường được.")]
        [SerializeField] private bool _blocksPrimary = true;
        [Tooltip("Kỹ năng Space: hủy kỹ năng/đòn đang ra, 0,2 s bất tử (quyết định 3).")]
        [SerializeField] private bool _isDash;
        [SerializeField, Min(0f)] private float _invulnerableTime = 0.2f;

        public string NameKey => _nameKey;
        /// <summary>Tên hiển thị (tiếng Việt; T22 chuyển sang bảng localization theo NameKey).</summary>
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name.Replace("ABL_", "") : _displayName;
        public AbilitySlot Slot => _slot;
        public float Cooldown => _cooldown;
        public int Charges => _charges;
        public float EnergyCost => _energyCost;
        public bool CooldownAfterEnd => _cooldownAfterEnd;
        public bool BlocksPrimary => _blocksPrimary;
        public bool IsDash => _isDash;
        public float InvulnerableTime => _invulnerableTime;

        /// <summary>Điều kiện riêng (ngoài hồi chiêu và năng lượng, AbilityRunner đã kiểm tra).</summary>
        public virtual bool CanActivate(AbilityContext ctx) => true;

        /// <summary>Thực thi kỹ năng. Coroutine được AbilityRunner chạy; kết thúc = kỹ năng xong.</summary>
        public abstract IEnumerator Execute(AbilityContext ctx);

        /// <summary>Bị hủy giữa chừng (lướt, chết, đổi lớp): dọn trạng thái tạm (tốc chạy, khiên...).</summary>
        public virtual void OnCancelled(AbilityContext ctx) { }

        /// <summary>Với kỹ năng "hồi chiêu sau khi kết thúc": có tính hồi chiêu lần này không (khiên: chỉ khi vỡ).</summary>
        public virtual bool ShouldStartCooldown(AbilityContext ctx) => true;

        /// <summary>Kỹ năng giữ nút (khiên, gồng tên): còn giữ nút không.</summary>
        protected static bool IsHeld(AbilityContext ctx, AbilitySlot slot) => ctx.Input.IsHeld(AbilityRunner.ButtonOf(slot));
    }
}
