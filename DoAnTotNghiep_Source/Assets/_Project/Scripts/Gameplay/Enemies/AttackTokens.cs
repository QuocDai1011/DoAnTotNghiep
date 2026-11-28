using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>
    /// "Vé" tấn công (TDD mục 5): mỗi người chơi chỉ bị tối đa <see cref="MaxPerTarget"/> quái cận chiến
    /// tấn công cùng lúc; quái không có vé thì đi vòng quanh. Giúp trận đánh công bằng và dễ đọc.
    /// Khóa là object bất kỳ (Health của người chơi) để test EditMode không cần scene.
    /// </summary>
    public static class AttackTokens
    {
        public const int MaxPerTarget = 2;

        private static readonly Dictionary<object, List<object>> s_holders = new();

        public static int CountFor(object target) =>
            target != null && s_holders.TryGetValue(target, out var list) ? list.Count : 0;

        public static bool Holds(object target, object holder) =>
            target != null && s_holders.TryGetValue(target, out var list) && list.Contains(holder);

        /// <summary>Còn vé cho <paramref name="holder"/> không (đã giữ vé thì luôn true).</summary>
        public static bool IsAvailable(object target, object holder) =>
            target != null && (Holds(target, holder) || CountFor(target) < MaxPerTarget);

        public static bool TryAcquire(object target, object holder)
        {
            if (target == null || holder == null) return false;
            if (!s_holders.TryGetValue(target, out var list))
            {
                list = new List<object>(MaxPerTarget);
                s_holders.Add(target, list);
            }
            if (list.Contains(holder)) return true;
            if (list.Count >= MaxPerTarget) return false;
            list.Add(holder);
            return true;
        }

        public static void Release(object target, object holder)
        {
            if (target != null && s_holders.TryGetValue(target, out var list)) list.Remove(holder);
        }

        /// <summary>Trả mọi vé của <paramref name="holder"/> (khi chết, bị trả về pool).</summary>
        public static void ReleaseAll(object holder)
        {
            foreach (var list in s_holders.Values) list.Remove(holder);
        }

        public static void Clear() => s_holders.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnEnterPlayMode() => Clear();
    }
}
