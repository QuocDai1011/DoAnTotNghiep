using System;
using System.Collections.Generic;
using MushroomHollow.Gameplay.Stats;
using UnityEngine;

namespace MushroomHollow.Gameplay.Items
{
    /// <summary>
    /// Túi vật phẩm của một người chơi trong run: vật phẩm cộng dồn khi nhặt nhiều lần (tối đa <see cref="ItemDefinition.MaxStacks"/>).
    /// Mỗi lần thay đổi thì tính lại toàn bộ chỉ số qua <see cref="PlayerStats"/>. Mất hết khi run kết thúc.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Inventory : MonoBehaviour
    {
        private readonly Dictionary<ItemDefinition, int> _stacks = new();
        private readonly List<ItemDefinition> _order = new();
        private PlayerStats _stats;

        public IReadOnlyList<ItemDefinition> Items => _order;
        public event Action<ItemDefinition, int> ItemAdded;

        private void Awake() => _stats = GetComponent<PlayerStats>();
        private void OnEnable() { if (_stats != null) _stats.CollectBonuses += Collect; }
        private void OnDisable() { if (_stats != null) _stats.CollectBonuses -= Collect; }

        public int StacksOf(ItemDefinition item) => item != null && _stacks.TryGetValue(item, out int n) ? n : 0;

        public bool CanAdd(ItemDefinition item) => item != null && StacksOf(item) < item.MaxStacks;

        public bool Add(ItemDefinition item)
        {
            if (!CanAdd(item)) return false;
            int n = StacksOf(item) + 1;
            _stacks[item] = n;
            if (n == 1) _order.Add(item);
            _stats?.Recompute();
            ItemAdded?.Invoke(item, n);
            return true;
        }

        public void Clear()
        {
            _stacks.Clear();
            _order.Clear();
            _stats?.Recompute();
        }

        private void Collect(StatSheet sheet)
        {
            foreach (ItemDefinition item in _order) item.ApplyTo(sheet, _stacks[item]);
        }

        /// <summary>Cộng dồn thuần (không cần component), dùng cho test EditMode.</summary>
        public static StatSheet Evaluate(IEnumerable<(ItemDefinition item, int stacks)> items, StatSheet sheet = null)
        {
            sheet ??= new StatSheet();
            sheet.ClearBonuses();
            foreach (var (item, stacks) in items) item.ApplyTo(sheet, Mathf.Min(stacks, item.MaxStacks));
            return sheet;
        }
    }
}
