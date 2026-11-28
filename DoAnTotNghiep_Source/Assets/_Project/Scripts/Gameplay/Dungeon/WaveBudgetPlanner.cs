using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Enemies;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>
    /// Chọn quái cho một đợt theo "ngân sách độ khó" (GDD mục 6): mỗi loại quái có giá
    /// (Slime 2, Nấm Phun 3, Bọ Cánh Cứng 5); bốc ngẫu nhiên theo seed các loại còn mua được
    /// cho tới khi hết ngân sách. Tối đa 2 quái Ranged và 1 Support mỗi đợt.
    /// Hàm thuần: cùng seed → cùng đợt quái.
    /// </summary>
    public static class WaveBudgetPlanner
    {
        public static List<WaveEntry> PlanWave(SeededRandom rng, IReadOnlyList<EnemyDefinition> pool, int budget,
            int maxRanged, int maxSupport)
        {
            var counts = new Dictionary<EnemyDefinition, int>();
            var order = new List<EnemyDefinition>();
            var affordable = new List<EnemyDefinition>(pool?.Count ?? 0);
            int remaining = budget, ranged = 0, support = 0;

            for (int guard = 0; guard < 64; guard++)
            {
                affordable.Clear();
                if (pool != null)
                {
                    foreach (EnemyDefinition e in pool)
                    {
                        if (e == null || e.Prefab == null || e.BudgetCost <= 0 || e.BudgetCost > remaining) continue;
                        if (e.Role == EnemyRole.Ranged && ranged >= maxRanged) continue;
                        if (e.Role == EnemyRole.Support && support >= maxSupport) continue;
                        if (e.Role == EnemyRole.Boss) continue;
                        affordable.Add(e);
                    }
                }
                if (affordable.Count == 0) break;

                EnemyDefinition pick = rng.Pick(affordable);
                remaining -= pick.BudgetCost;
                if (pick.Role == EnemyRole.Ranged) ranged++;
                if (pick.Role == EnemyRole.Support) support++;
                if (!counts.ContainsKey(pick)) { counts[pick] = 0; order.Add(pick); }
                counts[pick] += pick.GroupSize; // Dơi Đêm ra theo nhóm 3, giá tính cho cả nhóm
            }

            var result = new List<WaveEntry>(order.Count);
            foreach (EnemyDefinition e in order) result.Add(new WaveEntry { Enemy = e, Count = counts[e] });
            return result;
        }

        /// <summary>Lập toàn bộ đợt quái của một phòng.</summary>
        public static List<Wave> PlanRoom(SeededRandom rng, RoomTemplate template, FloorConfig cfg)
        {
            var waves = new List<Wave>();
            if (template == null || !template.HasEnemies) return waves;
            int count = rng.Range(template.WavesMin, template.WavesMax + 1);
            int budget = Mathf.Max(1, Mathf.RoundToInt(cfg.WaveBudget * template.BudgetMultiplier));
            for (int i = 0; i < count; i++)
            {
                var wave = new Wave { DelayBefore = i == 0 ? 0.6f : 1.2f };
                wave.Entries.AddRange(PlanWave(rng, cfg.Enemies, budget, cfg.MaxRangedPerWave, cfg.MaxSupportPerWave));
                if (wave.Entries.Count > 0) waves.Add(wave);
            }
            return waves;
        }

        public static int Cost(IEnumerable<WaveEntry> wave)
        {
            int sum = 0;
            foreach (WaveEntry e in wave) sum += e.Enemy.BudgetCost * (e.Count / e.Enemy.GroupSize);
            return sum;
        }
    }
}
