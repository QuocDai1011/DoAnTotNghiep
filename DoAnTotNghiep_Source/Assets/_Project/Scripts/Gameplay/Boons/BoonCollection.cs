using System;
using System.Collections.Generic;
using MushroomHollow.Gameplay.Abilities;
using UnityEngine;

namespace MushroomHollow.Gameplay.Boons
{
    /// <summary>
    /// Các phước lành người chơi đang có trong run. Nhận phước lành mới → cấp 1; nhận lại → cấp 2 (tối đa).
    /// Đổi lớp thì xóa hết (phước lành gắn với kỹ năng của lớp). Mất khi run kết thúc.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoonCollection : MonoBehaviour
    {
        private readonly List<BoonModifier> _boons = new();
        private AbilityRunner _runner;

        public IReadOnlyList<BoonModifier> Boons => _boons;
        public event Action<BoonDefinition, int> BoonChanged;

        private void Awake() => _runner = GetComponent<AbilityRunner>();

        public int LevelOf(BoonDefinition def)
        {
            foreach (BoonModifier b in _boons) if (b.Definition == def) return b.Level;
            return 0;
        }

        public bool CanTake(BoonDefinition def) => def != null && LevelOf(def) < BoonDefinition.MaxLevel;

        /// <summary>Nhận phước lành (hoặc nâng lên cấp 2). Trả về cấp mới, 0 nếu không nhận được.</summary>
        public int Add(BoonDefinition def)
        {
            if (!CanTake(def)) return 0;
            foreach (BoonModifier b in _boons)
            {
                if (b.Definition != def) continue;
                b.Level = Mathf.Min(BoonDefinition.MaxLevel, b.Level + 1);
                BoonChanged?.Invoke(def, b.Level);
                return b.Level;
            }
            var mod = new BoonModifier(def, 1);
            _boons.Add(mod);
            _runner?.Context.Modifiers.Add(mod);
            BoonChanged?.Invoke(def, 1);
            return 1;
        }

        public void Clear()
        {
            if (_runner != null) foreach (BoonModifier b in _boons) _runner.Context.Modifiers.Remove(b);
            _boons.Clear();
        }
    }
}
