using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomHollow.UI.Hud
{
    /// <summary>
    /// Bản đồ nhỏ góc trên phải (GDD mục 6): hiện các phòng đã khám phá, phòng kề bên (mờ, có màu loại phòng)
    /// và phòng Boss luôn hiện để người chơi biết hướng đi. Phòng hiện tại có viền trắng.
    /// Vẽ lại khi ghép tầng mới và khi vào phòng (EventBus), không vẽ mỗi khung hình.
    /// </summary>
    public sealed class MinimapView : MonoBehaviour
    {
        [SerializeField] private float _cell = 34f;
        [SerializeField] private float _room = 24f;
        [SerializeField] private Vector2 _panelSize = new(280f, 230f);

        private GameObject _root;
        private RectTransform _content;
        private FloorManager _floor;
        private readonly Dictionary<int, Image> _roomViews = new();
        private readonly List<GameObject> _spawned = new();
        private float _nextRefresh;

        public int VisibleRoomCount { get; private set; }

        private void Awake()
        {
            _root = UiKit.Canvas("Minimap", transform, 11, raycast: false);
            RectTransform panel = UiKit.Rect("Panel", _root.transform, new Color(0f, 0f, 0f, 0.45f))
                .Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -60f), _panelSize);
            _content = UiKit.Empty("Content", panel).Stretch(8f);
            panel.gameObject.AddComponent<RectMask2D>();
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FloorBuilt>(OnFloorBuilt);
            EventBus.Subscribe<RoomEntered>(OnRoomEntered);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FloorBuilt>(OnFloorBuilt);
            EventBus.Unsubscribe<RoomEntered>(OnRoomEntered);
        }

        private void OnFloorBuilt(FloorBuilt e)
        {
            _floor = e.Manager;
            Refresh();
        }

        private void OnRoomEntered(RoomEntered e) => Refresh();

        private void LateUpdate()
        {
            if (_floor == null) { if (_root.activeSelf) _root.SetActive(false); return; }
            // Cập nhật phòng hiện tại (có thể đổi khi đứng trong hành lang quay lại).
            if (Time.unscaledTime >= _nextRefresh) { _nextRefresh = Time.unscaledTime + 0.5f; Refresh(); }
        }

        public void Refresh()
        {
            foreach (GameObject go in _spawned) Destroy(go);
            _spawned.Clear();
            _roomViews.Clear();
            VisibleRoomCount = 0;
            if (_floor == null || _floor.Graph == null) { _root.SetActive(false); return; }
            _root.SetActive(true);

            RoomGraph g = _floor.Graph;
            RoomInstance current = _floor.RoomManager != null ? _floor.RoomManager.Current : null;
            Vector2Int center = current != null && current.Node != null ? current.Node.Cell : g.Start.Cell;

            // Phòng biết được: đã vào, kề phòng đã vào, phòng Boss.
            var known = new HashSet<RoomNode>();
            foreach (RoomInstance r in _floor.Rooms)
            {
                if (r == null || r.Node == null || !r.IsVisited) continue;
                known.Add(r.Node);
                foreach (RoomNode n in r.Node.Neighbors) known.Add(n);
            }
            known.Add(g.Start);
            if (g.Boss != null) known.Add(g.Boss);

            // Hành lang (vẽ trước).
            foreach (RoomNode a in known)
            {
                foreach (RoomNode b in a.Neighbors)
                {
                    if (b.Id < a.Id || !known.Contains(b)) continue;
                    Vector2 pa = ToUi(a.Cell, center), pb = ToUi(b.Cell, center);
                    RectTransform line = UiKit.Rect("Link", _content, new Color(0.8f, 0.8f, 0.75f, 0.6f));
                    Vector2 mid = (pa + pb) * 0.5f;
                    bool horizontal = Mathf.Abs(pa.y - pb.y) < 0.1f;
                    line.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), mid, horizontal ? new Vector2(_cell, 4f) : new Vector2(4f, _cell));
                    _spawned.Add(line.gameObject);
                }
            }

            foreach (RoomNode n in known)
            {
                RoomInstance inst = _floor.RoomOf(n);
                bool visited = inst != null && inst.IsVisited;
                Color c = RoomIcon.ColorOf(n.Type);
                if (!visited && n.Type != RoomType.Boss) c = new Color(c.r, c.g, c.b, 0.45f);
                bool isCurrent = inst != null && inst == current;
                if (isCurrent)
                {
                    RectTransform outline = UiKit.Rect("Current", _content, Color.white);
                    outline.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), ToUi(n.Cell, center), new Vector2(_room + 6f, _room + 6f));
                    _spawned.Add(outline.gameObject);
                }
                RectTransform box = UiKit.Rect("Room" + n.Id, _content, c);
                box.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), ToUi(n.Cell, center), new Vector2(_room, _room));
                _spawned.Add(box.gameObject);
                _roomViews[n.Id] = box.GetComponent<Image>();
                VisibleRoomCount++;
            }
        }

        private Vector2 ToUi(Vector2Int cell, Vector2Int center) => new((cell.x - center.x) * _cell, (cell.y - center.y) * _cell);

        public bool IsShown(int roomId) => _roomViews.ContainsKey(roomId);
    }
}
