using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// Đòn đặc trưng của một loại quái. Trạng thái Tấn công của FSM gọi <see cref="Begin"/>,
    /// rồi chờ <see cref="IsRunning"/> = false (ra đòn xong) để sang Hồi chiêu.
    /// Mỗi đòn tự chạy theo khung hình trong Update (vì não chỉ "nghĩ" 10 lần/giây) và phải có
    /// giai đoạn báo trước (telegraph) rõ ràng (GDD mục 5).
    /// </summary>
    public abstract class EnemyAttack : MonoBehaviour
    {
        protected EnemyBrain Brain { get; private set; }
        protected Health Target { get; private set; }

        public bool IsRunning { get; private set; }

        public void Begin(EnemyBrain brain, Health target)
        {
            Brain = brain;
            Target = target;
            IsRunning = true;
            OnBegin();
        }

        /// <summary>Hủy giữa chừng (bị choáng, chết, trả về pool).</summary>
        public void Cancel()
        {
            if (!IsRunning) return;
            IsRunning = false;
            OnCancel();
        }

        protected void Finish() => IsRunning = false;

        protected abstract void OnBegin();
        protected virtual void OnCancel() { }

        protected DamageInfo MakeDamage(float knockback) => new()
        {
            Source = Brain != null ? Brain.gameObject : gameObject,
            SourceTeam = Team.Enemy,
            BaseDamage = (Brain != null && Brain.Definition != null ? Brain.Definition.Damage : 1f) * EnemyScaling.DamageMultiplier,
            CritMultiplier = 1f,
            Knockback = knockback,
        };

        /// <summary>Hướng phẳng tới mục tiêu (mặc định: phía trước).</summary>
        protected Vector3 FlatDirectionToTarget()
        {
            if (Target == null) return transform.forward;
            Vector3 d = Target.transform.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }
    }
}
