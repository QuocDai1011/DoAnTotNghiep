using MushroomHollow.Gameplay.Enemies.FSM;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>Lớp gốc của 8 trạng thái: giữ tham chiếu tới EnemyBrain.</summary>
    public abstract class EnemyState : IState
    {
        protected readonly EnemyBrain Brain;
        protected EnemyState(EnemyBrain brain) => Brain = brain;
        public abstract string Name { get; }
        public virtual void Enter() { }
        public virtual void Tick(float dt) { }
        public virtual void Exit() { }
        public override string ToString() => Name;
    }

    /// <summary>Xuất hiện: đứng yên, hiệu ứng bào tử 0,8 s, không gây sát thương (GDD mục 6).</summary>
    public sealed class SpawnState : EnemyState
    {
        public SpawnState(EnemyBrain b) : base(b) { }
        public override string Name => "Spawn";
        public override void Enter() => Brain.Stop();
    }

    /// <summary>Tuần tra: đi chậm tới các điểm ngẫu nhiên quanh chỗ xuất hiện, nghỉ 1–2 s giữa các điểm.</summary>
    public sealed class PatrolState : EnemyState
    {
        private float _waitUntil;
        private bool _moving;

        public PatrolState(EnemyBrain b) : base(b) { }
        public override string Name => "Patrol";

        public override void Enter()
        {
            _moving = false;
            _waitUntil = Time.time + Random.Range(0.3f, 1f);
            Brain.Stop();
        }

        public override void Tick(float dt)
        {
            if (_moving)
            {
                if (Brain.ReachedDestination) { _moving = false; _waitUntil = Time.time + Random.Range(1f, 2f); Brain.Stop(); }
                return;
            }
            if (Time.time < _waitUntil) return;
            Vector2 r = Random.insideUnitCircle * Brain.PatrolRadius;
            Vector3 candidate = Brain.Home + new Vector3(r.x, 0f, r.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                Brain.MoveTo(hit.position, Brain.PatrolSpeedFactor, 0.2f);
                _moving = true;
            }
            else _waitUntil = Time.time + 0.5f;
        }
    }

    /// <summary>
    /// Truy đuổi. Cận chiến: lao tới mục tiêu; nếu đã hết "vé" tấn công thì đi vòng quanh ở bán kính an toàn.
    /// Bắn xa: tiến lại tới khi mục tiêu vào tầm bắn rồi dừng.
    /// </summary>
    public sealed class ChaseState : EnemyState
    {
        public ChaseState(EnemyBrain b) : base(b) { }
        public override string Name => "Chase";

        public override void Tick(float dt)
        {
            if (Brain.Target == null) return;
            Vector3 self = Brain.transform.position;
            Vector3 tp = Brain.Target.transform.position;
            float range = Brain.Definition.AttackRange;

            if (Brain.Definition.IsMelee)
            {
                bool tokenFree = AttackTokens.IsAvailable(Brain.Target, Brain);
                float orbitRadius = range + 1.5f;
                if (!tokenFree && Brain.DistanceToTarget < orbitRadius + 2f)
                {
                    Vector3 away = self - tp;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                    Vector3 dir = Quaternion.Euler(0f, 35f * Brain.OrbitSign, 0f) * away.normalized;
                    Brain.MoveTo(tp + dir * orbitRadius, 0.6f, 0.3f);
                    Brain.FaceTargetWhileMoving = true;
                    return;
                }
                Brain.FaceTargetWhileMoving = false;
                Brain.MoveTo(tp, 1f, range * 0.6f);
            }
            else
            {
                // Chưa thấy mục tiêu (bị tường che) thì đi thẳng tới để tìm góc bắn.
                float stop = Brain.Perception.TargetVisible ? range * 0.8f : 0.5f;
                Brain.MoveTo(tp, 1f, stop);
                Brain.FaceTargetWhileMoving = Brain.DistanceToTarget < range;
            }
        }

        public override void Exit() => Brain.FaceTargetWhileMoving = false;
    }

    /// <summary>Tấn công: đứng lại, quay về mục tiêu, phát đòn đặc trưng; xong thì sang Hồi chiêu.</summary>
    public sealed class AttackState : EnemyState
    {
        public AttackState(EnemyBrain b) : base(b) { }
        public override string Name => "Attack";

        public override void Enter()
        {
            Brain.Stop();
            Brain.FaceTargetImmediately();
            if (Brain.Attack != null) Brain.Attack.Begin(Brain, Brain.Target);
        }

        public override void Exit()
        {
            if (Brain.Attack != null) Brain.Attack.Cancel();
        }
    }

    /// <summary>Hồi chiêu: đứng nhìn mục tiêu trong <c>AttackCooldown</c> giây.</summary>
    public sealed class CooldownState : EnemyState
    {
        public float EndTime { get; private set; }

        public CooldownState(EnemyBrain b) : base(b) { }
        public override string Name => "Cooldown";

        public override void Enter()
        {
            Brain.Stop();
            Brain.FaceTarget = true;
            EndTime = Time.time + Brain.Definition.AttackCooldown / Mathf.Max(0.1f, Brain.AttackSpeedMultiplier);
        }

        public override void Exit() => Brain.FaceTarget = false;
    }

    /// <summary>Lùi giãn cách (quái bắn xa): chạy ra xa mục tiêu cho tới khi đủ khoảng cách.</summary>
    public sealed class RetreatState : EnemyState
    {
        public RetreatState(EnemyBrain b) : base(b) { }
        public override string Name => "Retreat";

        public override void Tick(float dt)
        {
            if (Brain.Target == null) return;
            Vector3 away = Brain.transform.position - Brain.Target.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -Brain.transform.forward;
            away.Normalize();

            // Thử thẳng ra sau, nếu vướng tường thì thử chéo trái/phải.
            for (int i = 0; i < 3; i++)
            {
                float angle = i == 0 ? 0f : (i == 1 ? 50f : -50f) * Brain.OrbitSign;
                Vector3 candidate = Brain.transform.position + Quaternion.Euler(0f, angle, 0f) * away * 3f;
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas)
                    && !NavMesh.Raycast(Brain.transform.position, hit.position, out _, NavMesh.AllAreas))
                {
                    Brain.MoveTo(hit.position, 0.9f, 0.1f);
                    return;
                }
            }
            Brain.Stop(); // bị dồn vào góc: đứng lại, sẽ quay về Truy đuổi/Tấn công
        }
    }

    /// <summary>Bị choáng: không hành động. Hết choáng được miễn choáng 2 s (TDD mục 5).</summary>
    public sealed class StunnedState : EnemyState
    {
        public StunnedState(EnemyBrain b) : base(b) { }
        public override string Name => "Stunned";

        public override void Enter()
        {
            Brain.Stop();
            if (Brain.Visual != null) Brain.Visual.SetStunned(true);
        }

        public override void Exit()
        {
            if (Brain.Visual != null) Brain.Visual.SetStunned(false);
        }
    }

    /// <summary>Chết: tắt hurtbox, tan thành bào tử, báo cho phòng, rồi trả về pool.</summary>
    public sealed class DeadState : EnemyState
    {
        public DeadState(EnemyBrain b) : base(b) { }
        public override string Name => "Dead";
        public override void Enter() => Brain.OnEnterDead();
    }
}
