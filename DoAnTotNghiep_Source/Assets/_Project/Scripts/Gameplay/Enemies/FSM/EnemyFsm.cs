namespace MushroomHollow.Gameplay.Enemies.FSM
{
    /// <summary>
    /// Các câu hỏi FSM của quái thường cần trả lời. EnemyBrain cài đặt interface này;
    /// test EditMode dùng bản giả để kiểm tra bảng chuyển trạng thái mà không cần scene.
    /// </summary>
    public interface IEnemyConditions
    {
        bool IsDead { get; }
        bool IsStunned { get; }
        bool SpawnFinished { get; }
        bool HasTarget { get; }
        bool InAttackRange { get; }
        /// <summary>Quái bắn xa đang bị áp sát (dưới khoảng cách muốn giữ).</summary>
        bool TooClose { get; }
        /// <summary>Đã đủ khoảng cách sau khi lùi (có độ trễ để không giật qua lại).</summary>
        bool FarEnough { get; }
        /// <summary>Xin "vé" tấn công (quái cận chiến, TDD mục 5). Quái bắn xa luôn được.</summary>
        bool TryAcquireAttackToken();
        bool AttackFinished { get; }
        bool CooldownFinished { get; }
    }

    /// <summary>8 trạng thái của quái thường (sơ đồ TDD mục 5).</summary>
    public sealed class EnemyStateSet
    {
        public IState Spawn, Patrol, Chase, Attack, Cooldown, Retreat, Stunned, Dead;
    }

    /// <summary>
    /// Bảng chuyển trạng thái của quái thường, theo sơ đồ TDD mục 5:
    /// Xuất hiện →(0,8 s) Tuần tra →(thấy mục tiêu) Truy đuổi →(trong tầm đánh) Tấn công
    /// →(ra đòn xong) Hồi chiêu →(hết hồi chiêu) Truy đuổi. Truy đuổi ⇄ Lùi giãn cách (quá gần, bắn xa).
    /// Từ mọi trạng thái: Chết, Bị choáng.
    /// </summary>
    public static class EnemyFsm
    {
        public static StateMachine Build(EnemyStateSet s, IEnemyConditions c)
        {
            var sm = new StateMachine();

            // Từ mọi trạng thái (xét trước). Chết ưu tiên hơn choáng.
            sm.AddAny(s.Dead, () => c.IsDead);
            sm.AddAny(s.Stunned, () => c.IsStunned && !c.IsDead);

            sm.AddTransition(s.Spawn, s.Patrol, () => c.SpawnFinished);

            sm.AddTransition(s.Patrol, s.Chase, () => c.HasTarget);

            sm.AddTransition(s.Chase, s.Patrol, () => !c.HasTarget);
            sm.AddTransition(s.Chase, s.Retreat, () => c.TooClose);
            sm.AddTransition(s.Chase, s.Attack, () => c.InAttackRange && c.TryAcquireAttackToken());

            sm.AddTransition(s.Retreat, s.Patrol, () => !c.HasTarget);
            sm.AddTransition(s.Retreat, s.Chase, () => c.FarEnough);

            sm.AddTransition(s.Attack, s.Cooldown, () => c.AttackFinished);

            sm.AddTransition(s.Cooldown, s.Chase, () => c.CooldownFinished);

            sm.AddTransition(s.Stunned, s.Chase, () => !c.IsStunned && c.HasTarget);
            sm.AddTransition(s.Stunned, s.Patrol, () => !c.IsStunned);

            sm.SetState(s.Spawn);
            return sm;
        }
    }
}
