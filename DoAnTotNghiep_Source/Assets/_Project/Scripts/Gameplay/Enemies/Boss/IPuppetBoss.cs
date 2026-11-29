using System;
using System.Collections.Generic;
using MushroomHollow.Gameplay.AI.BT;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies.Boss
{
    /// <summary>
    /// Boss đồng bộ được qua mạng (co-op T17–T18): ở máy không phải Master, boss là "con rối" – không chạy cây hành vi,
    /// vị trí/máu/phase theo ảnh chụp phòng, chiêu thức được diễn lại theo cue (id chiêu, điểm mục tiêu, seed ngẫu nhiên).
    /// Sát thương của bản diễn lại bị NetGate chặn; chỉ Master quyết định trúng hay không.
    /// </summary>
    public interface IPuppetBoss
    {
        bool IsPuppet { get; }
        void SetPuppet(bool on);

        /// <summary>Master bắt đầu một chiêu (id, điểm mục tiêu, seed).</summary>
        event Action<byte, Vector3, int> SkillCue;

        void PuppetCue(byte id, Vector3 point, int seed);

        /// <summary>Theo phase của Master; <paramref name="flag"/> là trạng thái riêng của boss (Vua Slime: đã nhập lại).</summary>
        void PuppetPhase(int phase, bool flag);

        /// <summary>Trạng thái riêng gửi kèm phase (Vua Slime: Merged).</summary>
        bool PhaseFlag { get; }
    }

    /// <summary>
    /// Danh sách chiêu của một boss để diễn lại ở con rối: mỗi chiêu (ActionNode của cây hành vi) được đăng ký một id;
    /// con rối nhận id thì chạy đúng enter → tick cho tới khi xong.
    /// </summary>
    public sealed class BossActionReplay
    {
        private readonly List<(Func<float, BtStatus> tick, Action enter, Action abort)> _actions = new();
        private int _running = -1;

        public bool IsRunning => _running >= 0;

        public int Register(Func<float, BtStatus> tick, Action enter, Action abort)
        {
            _actions.Add((tick, enter, abort));
            return _actions.Count - 1;
        }

        public void Start(int id)
        {
            if (id < 0 || id >= _actions.Count) return;
            Abort();
            _running = id;
            _actions[id].enter?.Invoke();
        }

        public void Tick(float dt)
        {
            if (_running < 0) return;
            if (_actions[_running].tick(dt) != BtStatus.Running) _running = -1;
        }

        public void Abort()
        {
            if (_running < 0) return;
            Action abort = _actions[_running].abort;
            _running = -1;
            abort?.Invoke();
        }
    }
}
