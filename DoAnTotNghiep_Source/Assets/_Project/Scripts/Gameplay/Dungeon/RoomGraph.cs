using System.Collections.Generic;
using System.Text;
using MushroomHollow.Data;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>Hướng cửa, mã hóa 4 bit (TDD mục 6 bước 4): Bắc=1, Đông=2, Nam=4, Tây=8.</summary>
    [System.Flags]
    public enum DoorMask : byte
    {
        None = 0,
        North = 1, // +z
        East = 2,  // +x
        South = 4, // -z
        West = 8,  // -x
    }

    /// <summary>Một phòng = một ô trên lưới.</summary>
    public sealed class RoomNode
    {
        public int Id { get; }
        public Vector2Int Cell { get; }
        public RoomType Type { get; internal set; } = RoomType.Combat;
        public bool IsMainPath { get; internal set; }
        /// <summary>Thứ tự trên đường chính (0 = Bắt đầu), -1 nếu nằm trên nhánh.</summary>
        public int MainIndex { get; internal set; } = -1;
        /// <summary>Số nhánh (0..), -1 nếu trên đường chính.</summary>
        public int BranchIndex { get; internal set; } = -1;
        /// <summary>Khoảng cách tới Bắt đầu theo số cửa phải đi qua (BFS).</summary>
        public int Depth { get; internal set; } = -1;
        public DoorMask Doors { get; internal set; }

        internal readonly List<RoomNode> Links = new(4);
        public IReadOnlyList<RoomNode> Neighbors => Links;
        public bool IsLeaf => Links.Count == 1;

        internal RoomNode(int id, Vector2Int cell)
        {
            Id = id;
            Cell = cell;
        }

        public override string ToString() => $"#{Id} {Type} {Cell}";
    }

    /// <summary>
    /// Đồ thị phòng của một tầng: các ô trên lưới và cửa nối giữa chúng. Đồ thị luôn là cây (không có vòng).
    /// Dữ liệu thuần, không phụ thuộc scene, nên test EditMode và cửa sổ Dungeon Preview dùng trực tiếp.
    /// </summary>
    public sealed class RoomGraph
    {
        public static readonly Vector2Int[] Directions =
        {
            new(0, 1), new(1, 0), new(0, -1), new(-1, 0), // Bắc, Đông, Nam, Tây
        };

        private readonly Dictionary<Vector2Int, RoomNode> _byCell = new();
        private readonly List<RoomNode> _rooms = new();
        private readonly List<RoomNode> _mainPath = new();
        private readonly List<List<RoomNode>> _branches = new();
        private int _edgeCount;

        public IReadOnlyList<RoomNode> Rooms => _rooms;
        public IReadOnlyList<RoomNode> MainPath => _mainPath;
        public IReadOnlyList<IReadOnlyList<RoomNode>> Branches => _branches;
        public int EdgeCount => _edgeCount;
        public int Count => _rooms.Count;
        public RoomNode Start => _mainPath.Count > 0 ? _mainPath[0] : null;
        public RoomNode Boss => _mainPath.Count > 0 ? _mainPath[^1] : null;
        /// <summary>Seed thực sự tạo ra đồ thị (sau các lần sinh lại).</summary>
        public int Seed { get; internal set; }

        public bool Has(Vector2Int cell) => _byCell.ContainsKey(cell);
        public RoomNode Get(Vector2Int cell) => _byCell.TryGetValue(cell, out RoomNode n) ? n : null;

        internal RoomNode Add(Vector2Int cell)
        {
            var node = new RoomNode(_rooms.Count, cell);
            _byCell.Add(cell, node);
            _rooms.Add(node);
            return node;
        }

        internal void AppendMain(RoomNode node)
        {
            node.IsMainPath = true;
            node.MainIndex = _mainPath.Count;
            _mainPath.Add(node);
        }

        /// <summary>Lùi một bước trên đường chính (bị kẹt khi random walk). Trả về ô mới ở cuối.</summary>
        internal RoomNode Backtrack()
        {
            RoomNode last = _mainPath[^1];
            _mainPath.RemoveAt(_mainPath.Count - 1);
            Remove(last);
            return _mainPath.Count > 0 ? _mainPath[^1] : null;
        }

        internal List<RoomNode> NewBranch()
        {
            var b = new List<RoomNode>(2);
            _branches.Add(b);
            return b;
        }

        internal void Connect(RoomNode a, RoomNode b)
        {
            if (a.Links.Contains(b)) return;
            a.Links.Add(b);
            b.Links.Add(a);
            a.Doors |= DoorTowards(a.Cell, b.Cell);
            b.Doors |= DoorTowards(b.Cell, a.Cell);
            _edgeCount++;
        }

        private void Remove(RoomNode node)
        {
            foreach (RoomNode other in node.Links)
            {
                other.Links.Remove(node);
                other.Doors &= ~DoorTowards(other.Cell, node.Cell);
                _edgeCount--;
            }
            node.Links.Clear();
            _byCell.Remove(node.Cell);
            _rooms.Remove(node);
        }

        public static DoorMask DoorTowards(Vector2Int from, Vector2Int to)
        {
            Vector2Int d = to - from;
            if (d == Vector2Int.up) return DoorMask.North;
            if (d == Vector2Int.right) return DoorMask.East;
            if (d == Vector2Int.down) return DoorMask.South;
            if (d == Vector2Int.left) return DoorMask.West;
            return DoorMask.None;
        }

        /// <summary>Số ô có phòng nằm kề <paramref name="cell"/> trên lưới (không tính <paramref name="except"/>).</summary>
        public int OccupiedNeighbors(Vector2Int cell, Vector2Int? except = null)
        {
            int n = 0;
            foreach (Vector2Int d in Directions)
            {
                Vector2Int c = cell + d;
                if (except.HasValue && c == except.Value) continue;
                if (_byCell.ContainsKey(c)) n++;
            }
            return n;
        }

        /// <summary>BFS từ phòng Bắt đầu, ghi <see cref="RoomNode.Depth"/>.</summary>
        public void ComputeDepths()
        {
            foreach (RoomNode r in _rooms) r.Depth = -1;
            if (Start == null) return;
            var queue = new Queue<RoomNode>();
            Start.Depth = 0;
            queue.Enqueue(Start);
            while (queue.Count > 0)
            {
                RoomNode cur = queue.Dequeue();
                foreach (RoomNode next in cur.Links)
                {
                    if (next.Depth >= 0) continue;
                    next.Depth = cur.Depth + 1;
                    queue.Enqueue(next);
                }
            }
        }

        public RectInt Bounds()
        {
            if (_rooms.Count == 0) return new RectInt();
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (RoomNode r in _rooms)
            {
                minX = Mathf.Min(minX, r.Cell.x); maxX = Mathf.Max(maxX, r.Cell.x);
                minY = Mathf.Min(minY, r.Cell.y); maxY = Mathf.Max(maxY, r.Cell.y);
            }
            return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        /// <summary>Chuỗi mô tả duy nhất của đồ thị (để so sánh "cùng seed → cùng tầng").</summary>
        public string Signature()
        {
            var sb = new StringBuilder();
            foreach (RoomNode r in _rooms)
                sb.Append(r.Cell.x).Append(',').Append(r.Cell.y).Append(':').Append((int)r.Type).Append(':').Append((int)r.Doors).Append(';');
            return sb.ToString();
        }
    }
}
