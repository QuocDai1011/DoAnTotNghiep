using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>Kết quả sinh một tầng.</summary>
    public sealed class GenerationResult
    {
        public RoomGraph Graph;
        /// <summary>Seed yêu cầu ban đầu.</summary>
        public int RequestedSeed;
        /// <summary>Số lần đã sinh (1 = được ngay lần đầu).</summary>
        public int Attempts;
        public bool IsValid;
        /// <summary>Vi phạm của lần sinh cuối cùng (rỗng nếu hợp lệ).</summary>
        public List<string> Violations = new();
    }

    /// <summary>
    /// Bộ sinh bố cục tầng (TDD mục 6, bước 1–3). Hàm thuần: cùng seed + cùng FloorConfig → cùng đồ thị.
    /// 1) Đường chính: random walk từ (0,0), ưu tiên ô xa gốc, kẹt thì lùi (backtrack).
    /// 2) Nhánh phụ: mọc từ ô trên đường chính, ô nhánh không được kề ô nào khác ngoài ô cha → đồ thị là cây.
    /// 3) Gán loại phòng: BFS tính độ sâu; cuối đường chính là Boss, 1–2 bước trước là Tinh anh,
    ///    cuối nhánh: 1 Cửa hàng + còn lại theo trọng số; còn lại là Chiến đấu.
    /// Kiểm tra ràng buộc; vi phạm thì sinh lại với seed con Hash(seed, lần thử) (tối đa <see cref="FloorConfig.MaxAttempts"/> lần).
    /// Khoảng 9% lần sinh đầu bị loại (không đủ chỗ trống cho đủ 3 nhánh), nên xác suất hỏng cả 10 lần ≈ 10⁻¹⁰.
    /// </summary>
    public static class DungeonGenerator
    {
        public static GenerationResult Generate(int seed, FloorConfig cfg)
        {
            var result = new GenerationResult { RequestedSeed = seed };
            for (int attempt = 0; attempt < cfg.MaxAttempts; attempt++)
            {
                // TDD ghi "seed + 1"; dùng Hash(seed, lần thử) để seed n sinh lại không trùng đúng tầng của seed n + 1.
                int s = attempt == 0 ? seed : SeedHash.Combine(seed, attempt);
                RoomGraph g = GenerateOnce(s, cfg);
                result.Graph = g;
                result.Attempts = attempt + 1;
                result.Violations.Clear();
                Validate(g, cfg, result.Violations);
                if (result.Violations.Count == 0)
                {
                    result.IsValid = true;
                    return result;
                }
            }
            return result;
        }

        /// <summary>Một lần sinh, chưa kiểm tra ràng buộc.</summary>
        public static RoomGraph GenerateOnce(int seed, FloorConfig cfg)
        {
            var rng = new SeededRandom(seed);
            var g = new RoomGraph { Seed = seed };

            BuildMainPath(g, cfg, rng);
            GrowBranches(g, cfg, rng);
            g.ComputeDepths();
            AssignTypes(g, cfg, rng);
            return g;
        }

        // ---------- Bước 1: đường chính ----------
        private static readonly List<Vector2Int> s_options = new(4);

        private static void BuildMainPath(RoomGraph g, FloorConfig cfg, SeededRandom rng)
        {
            int mainLen = rng.Range(cfg.MainMin, cfg.MainMax + 1);
            var deadEnds = new HashSet<Vector2Int>();
            RoomNode cur = g.Add(Vector2Int.zero);
            g.AppendMain(cur);

            int guard = 0;
            while (g.MainPath.Count < mainLen && guard++ < 1000)
            {
                s_options.Clear();
                foreach (Vector2Int d in RoomGraph.Directions)
                {
                    Vector2Int c = cur.Cell + d;
                    // Ô mới chỉ được kề ô hiện tại, để đường chính không tự chạm vào mình (giữ đồ thị là cây gọn).
                    if (!g.Has(c) && !deadEnds.Contains(c) && g.OccupiedNeighbors(c, cur.Cell) == 0) s_options.Add(c);
                }
                if (s_options.Count == 0)
                {
                    if (g.MainPath.Count == 1) break; // không thể xảy ra trên lưới vô hạn, phòng hờ
                    deadEnds.Add(cur.Cell);
                    cur = g.Backtrack();
                    continue;
                }
                // Ưu tiên ô xa gốc (TDD): trọng số 1 + khoảng cách Manhattan tới (0,0).
                Vector2Int next = rng.WeightedPick(s_options, c => 1f + Mathf.Abs(c.x) + Mathf.Abs(c.y));
                RoomNode node = g.Add(next);
                g.Connect(cur, node);
                g.AppendMain(node);
                cur = node;
            }
        }

        // ---------- Bước 2: nhánh phụ ----------
        private static void GrowBranches(RoomGraph g, FloorConfig cfg, SeededRandom rng)
        {
            int mainLen = g.MainPath.Count;
            List<int> lengths = PlanBranchLengths(mainLen, cfg, rng);
            lengths.Sort((a, b) => b.CompareTo(a)); // nhánh dài đặt trước, khi còn nhiều chỗ trống

            // Ô gốc: trừ Boss và ô ngay trước Boss (nhánh từ đó sẽ xa Bắt đầu bằng hoặc hơn Boss).
            var roots = new List<RoomNode>();
            for (int i = 0; i <= mainLen - 3; i++) roots.Add(g.MainPath[i]);

            var cells = new List<Vector2Int>(2);
            for (int b = 0; b < lengths.Count; b++)
            {
                rng.Shuffle(roots);
                bool placed = false;
                // Thử độ dài đã định; không đặt được ở đâu thì mới chấp nhận ngắn hơn (có thể bị loại khi kiểm tra tổng).
                for (int length = lengths[b]; length >= cfg.BranchMin && !placed; length--)
                {
                    foreach (RoomNode root in roots)
                    {
                        // Không để nhánh sâu bằng Boss: độ sâu cuối nhánh = MainIndex + length < mainLen − 1.
                        if (root.MainIndex + length > mainLen - 2) continue;
                        if (!TryPlanBranch(g, root, length, rng, cells)) continue;
                        CommitBranch(g, root, cells, g.Branches.Count);
                        placed = true;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Chọn trước độ dài các nhánh sao cho tổng số phòng nằm trong [TotalMin, TotalMax]:
        /// bốc ngẫu nhiên từng nhánh, rồi chỉnh từng bước một nhánh ngẫu nhiên cho tới khi vừa.
        /// </summary>
        private static List<int> PlanBranchLengths(int mainLen, FloorConfig cfg, SeededRandom rng)
        {
            var lengths = new List<int>(cfg.BranchCount);
            int sum = 0;
            for (int i = 0; i < cfg.BranchCount; i++)
            {
                int l = rng.Range(cfg.BranchMin, cfg.BranchMax + 1);
                lengths.Add(l);
                sum += l;
            }
            int lo = cfg.TotalMin - mainLen, hi = cfg.TotalMax - mainLen;
            for (int guard = 0; guard < 32 && lengths.Count > 0 && (sum < lo || sum > hi); guard++)
            {
                int i = rng.Range(0, lengths.Count);
                if (sum < lo && lengths[i] < cfg.BranchMax) { lengths[i]++; sum++; }
                else if (sum > hi && lengths[i] > cfg.BranchMin) { lengths[i]--; sum--; }
            }
            return lengths;
        }

        /// <summary>
        /// Tìm đường cho một nhánh dài đúng <paramref name="length"/> (chưa thêm vào đồ thị).
        /// Ô nhánh không được kề ô nào khác ngoài ô cha, kể cả các ô của chính nhánh này.
        /// </summary>
        private static bool TryPlanBranch(RoomGraph g, RoomNode root, int length, SeededRandom rng, List<Vector2Int> cells)
        {
            cells.Clear();
            return PlanStep(g, root.Cell, length, rng, cells);
        }

        /// <summary>Tìm kiếm theo chiều sâu, thử các hướng theo thứ tự ngẫu nhiên; ngõ cụt thì lùi lại thử hướng khác.</summary>
        private static bool PlanStep(RoomGraph g, Vector2Int cur, int remaining, SeededRandom rng, List<Vector2Int> cells)
        {
            if (remaining == 0) return true;
            var options = new List<Vector2Int>(4);
            foreach (Vector2Int d in RoomGraph.Directions)
            {
                Vector2Int c = cur + d;
                if (g.Has(c) || cells.Contains(c) || g.OccupiedNeighbors(c, cur) > 0) continue;
                if (TouchesPlanned(c, cur, cells)) continue;
                options.Add(c);
            }
            rng.Shuffle(options);
            foreach (Vector2Int c in options)
            {
                cells.Add(c);
                if (PlanStep(g, c, remaining - 1, rng, cells)) return true;
                cells.RemoveAt(cells.Count - 1);
            }
            return false;
        }

        private static bool TouchesPlanned(Vector2Int c, Vector2Int parent, List<Vector2Int> planned)
        {
            foreach (Vector2Int p in planned)
                if (p != parent && Mathf.Abs(p.x - c.x) + Mathf.Abs(p.y - c.y) == 1) return true;
            return false;
        }

        private static void CommitBranch(RoomGraph g, RoomNode root, List<Vector2Int> cells, int branchIndex)
        {
            List<RoomNode> branch = g.NewBranch();
            RoomNode cur = root;
            foreach (Vector2Int c in cells)
            {
                RoomNode node = g.Add(c);
                node.BranchIndex = branchIndex;
                g.Connect(cur, node);
                branch.Add(node);
                cur = node;
            }
        }

        // ---------- Bước 3: gán loại phòng ----------
        private static readonly List<RoomNode> s_leaves = new();

        private static void AssignTypes(RoomGraph g, FloorConfig cfg, SeededRandom rng)
        {
            foreach (RoomNode r in g.Rooms) r.Type = RoomType.Combat;
            if (g.MainPath.Count == 0) return;

            g.Start.Type = RoomType.Start;
            g.Boss.Type = RoomType.Boss;

            int bossIndex = g.MainPath.Count - 1;
            int before = rng.Range(cfg.EliteMinBeforeBoss, cfg.EliteMaxBeforeBoss + 1);
            int eliteIndex = Mathf.Max(1, bossIndex - before);
            if (eliteIndex < bossIndex) g.MainPath[eliteIndex].Type = RoomType.Elite;

            s_leaves.Clear();
            foreach (IReadOnlyList<RoomNode> b in g.Branches) if (b.Count > 0) s_leaves.Add(b[b.Count - 1]);
            rng.Shuffle(s_leaves);

            int start = 0;
            if (cfg.GuaranteedShop && s_leaves.Count > 0)
            {
                s_leaves[0].Type = RoomType.Shop;
                start = 1;
            }
            RoomTypeWeight[] weights = cfg.LeafWeights;
            for (int i = start; i < s_leaves.Count; i++)
                s_leaves[i].Type = weights != null && weights.Length > 0 ? rng.WeightedPick(weights, w => w.Weight).Type : RoomType.Chest;
        }

        // ---------- Kiểm tra ràng buộc (GDD mục 6 + quyết định 2) ----------
        public static void Validate(RoomGraph g, FloorConfig cfg, List<string> violations)
        {
            int total = g.Count;
            if (total < cfg.TotalMin || total > cfg.TotalMax)
                violations.Add($"Tổng {total} phòng, cần {cfg.TotalMin}–{cfg.TotalMax}");

            int main = g.MainPath.Count;
            if (main < cfg.MainMin || main > cfg.MainMax)
                violations.Add($"Đường chính {main} phòng, cần {cfg.MainMin}–{cfg.MainMax}");

            if (g.Branches.Count != cfg.BranchCount)
                violations.Add($"Có {g.Branches.Count} nhánh, cần {cfg.BranchCount}");
            foreach (IReadOnlyList<RoomNode> b in g.Branches)
                if (b.Count < cfg.BranchMin || b.Count > cfg.BranchMax)
                    violations.Add($"Nhánh dài {b.Count}, cần {cfg.BranchMin}–{cfg.BranchMax}");

            // Là cây: liên thông và số cạnh = số đỉnh − 1.
            if (g.EdgeCount != total - 1) violations.Add($"Không phải cây: {g.EdgeCount} cạnh / {total} phòng");
            foreach (RoomNode r in g.Rooms)
                if (r.Depth < 0) { violations.Add("Có phòng không nối tới Bắt đầu"); break; }

            int starts = 0, bosses = 0, shops = 0;
            foreach (RoomNode r in g.Rooms)
            {
                if (r.Type == RoomType.Start) starts++;
                if (r.Type == RoomType.Boss) bosses++;
                if (r.Type == RoomType.Shop) shops++;
            }
            if (starts != 1) violations.Add($"Có {starts} phòng Bắt đầu");
            if (bosses != 1) violations.Add($"Có {bosses} phòng Boss");
            if (cfg.GuaranteedShop && shops != 1) violations.Add($"Có {shops} Cửa hàng, cần đúng 1");

            RoomNode boss = g.Boss;
            if (boss != null)
            {
                foreach (RoomNode r in g.Rooms)
                    if (r != boss && r.Depth >= boss.Depth) { violations.Add($"Boss không xa nhất: {r} sâu {r.Depth} ≥ {boss.Depth}"); break; }
            }

            RoomNode elite = null;
            foreach (RoomNode r in g.Rooms) if (r.Type == RoomType.Elite) elite = r;
            if (elite == null) violations.Add("Thiếu phòng Tinh anh");
            else if (!elite.IsMainPath) violations.Add("Tinh anh không nằm trên đường chính");
            else if (boss != null)
            {
                int gap = boss.MainIndex - elite.MainIndex;
                if (gap < cfg.EliteMinBeforeBoss || gap > cfg.EliteMaxBeforeBoss)
                    violations.Add($"Tinh anh cách Boss {gap} bước, cần {cfg.EliteMinBeforeBoss}–{cfg.EliteMaxBeforeBoss}");
            }

            // Không có hai Cửa hàng hoặc hai Rương kề nhau trên lưới.
            foreach (RoomNode r in g.Rooms)
            {
                if (r.Type != RoomType.Shop && r.Type != RoomType.Chest) continue;
                foreach (Vector2Int d in RoomGraph.Directions)
                {
                    RoomNode n = g.Get(r.Cell + d);
                    if (n != null && n.Type == r.Type && n.Id > r.Id) violations.Add($"Hai phòng {r.Type} kề nhau: {r.Cell} và {n.Cell}");
                }
            }
        }
    }
}
