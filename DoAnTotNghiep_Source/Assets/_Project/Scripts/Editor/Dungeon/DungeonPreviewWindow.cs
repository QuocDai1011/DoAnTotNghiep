using System.Collections.Generic;
using System.Diagnostics;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Dungeon;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Editor.Dungeon
{
    /// <summary>
    /// Cửa sổ "Dungeon Preview" (TDD mục 6): nhập seed, xem sơ đồ ô và loại phòng ngay trong Editor
    /// mà không cần Play. Có nút chạy thử 1.000 seed để lấy số liệu cho chương Đánh giá.
    /// </summary>
    public sealed class DungeonPreviewWindow : EditorWindow
    {
        private const string DefaultConfigPath = "Assets/_Project/Data/Floors/FLR_Floor1.asset";

        private FloorConfig _config;
        private int _seed = 12345;
        private GenerationResult _result;
        private double _lastMs;
        private string _batchReport;
        private Vector2 _scroll;

        [MenuItem("Mushroom Hollow/Dungeon/Dungeon Preview")]
        public static void Open()
        {
            var w = GetWindow<DungeonPreviewWindow>("Dungeon Preview");
            w.minSize = new Vector2(520f, 560f);
        }

        private void OnEnable()
        {
            if (_config == null) _config = AssetDatabase.LoadAssetAtPath<FloorConfig>(DefaultConfigPath);
            Regenerate();
        }

        private FloorConfig Config => _config != null ? _config : (_fallback ??= FloorConfig.CreateDefault());
        private FloorConfig _fallback;

        private void Regenerate()
        {
            var sw = Stopwatch.StartNew();
            _result = DungeonGenerator.Generate(_seed, Config);
            sw.Stop();
            _lastMs = sw.Elapsed.TotalMilliseconds;
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            _config = (FloorConfig)EditorGUILayout.ObjectField("Floor Config", _config, typeof(FloorConfig), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                _seed = EditorGUILayout.IntField("Seed", _seed);
                if (GUILayout.Button("◀", GUILayout.Width(28f))) _seed--;
                if (GUILayout.Button("▶", GUILayout.Width(28f))) _seed++;
                if (GUILayout.Button("Ngẫu nhiên", GUILayout.Width(90f))) _seed = Random.Range(int.MinValue, int.MaxValue);
            }
            if (EditorGUI.EndChangeCheck()) Regenerate();

            if (_result?.Graph == null) return;
            RoomGraph g = _result.Graph;

            string status = _result.IsValid ? "<color=#6c6>HỢP LỆ</color>" : "<color=#e66>KHÔNG HỢP LỆ</color>";
            var rich = new GUIStyle(EditorStyles.label) { richText = true, wordWrap = true };
            EditorGUILayout.LabelField(
                $"{status} · {g.Count} phòng · đường chính {g.MainPath.Count} · {g.Branches.Count} nhánh · " +
                $"sinh {_result.Attempts} lần (seed dùng: {g.Seed}) · {_lastMs:0.00} ms", rich);
            foreach (string v in _result.Violations) EditorGUILayout.HelpBox(v, MessageType.Warning);

            Rect area = GUILayoutUtility.GetRect(position.width - 20f, 360f, GUILayout.ExpandWidth(true));
            DrawGraph(area, g);
            DrawLegend();

            EditorGUILayout.Space();
            if (GUILayout.Button("Chạy thử 1.000 seed (từ seed hiện tại)")) RunBatch(1000);
            if (!string.IsNullOrEmpty(_batchReport))
            {
                _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(110f));
                EditorGUILayout.HelpBox(_batchReport, MessageType.Info);
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawGraph(Rect area, RoomGraph g)
        {
            EditorGUI.DrawRect(area, new Color(0.13f, 0.13f, 0.14f));
            RectInt b = g.Bounds();
            float cell = Mathf.Min(area.width / (b.width + 1), area.height / (b.height + 1), 64f);
            float size = cell * 0.7f;
            Vector2 origin = new(area.center.x - (b.width - 1) * cell * 0.5f, area.center.y + (b.height - 1) * cell * 0.5f);

            Vector2 Center(Vector2Int c) => origin + new Vector2((c.x - b.xMin) * cell, -(c.y - b.yMin) * cell);

            // Cửa nối (vẽ trước để nằm dưới ô).
            Handles.BeginGUI();
            foreach (RoomNode r in g.Rooms)
            {
                foreach (RoomNode n in r.Neighbors)
                {
                    if (n.Id < r.Id) continue;
                    Handles.color = r.IsMainPath && n.IsMainPath ? new Color(1f, 0.85f, 0.3f) : new Color(0.7f, 0.7f, 0.7f);
                    Handles.DrawAAPolyLine(r.IsMainPath && n.IsMainPath ? 5f : 3f, Center(r.Cell), Center(n.Cell));
                }
            }
            Handles.EndGUI();

            var label = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.black } };
            var small = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.LowerRight, normal = { textColor = new Color(0f, 0f, 0f, 0.7f) } };
            foreach (RoomNode r in g.Rooms)
            {
                Vector2 c = Center(r.Cell);
                var rect = new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size);
                EditorGUI.DrawRect(rect, ColorOf(r.Type));
                GUI.Label(rect, ShortName(r.Type), label);
                GUI.Label(rect, r.Depth.ToString(), small);
            }
        }

        private static void DrawLegend()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (RoomType t in System.Enum.GetValues(typeof(RoomType)))
                {
                    Rect r = GUILayoutUtility.GetRect(14f, 14f, GUILayout.Width(14f));
                    EditorGUI.DrawRect(r, ColorOf(t));
                    GUILayout.Label($"{ShortName(t)} {t}", EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                }
            }
            EditorGUILayout.LabelField("Số nhỏ góc ô = khoảng cách tới Bắt đầu (BFS). Đường vàng = đường chính.", EditorStyles.miniLabel);
        }

        private void RunBatch(int count)
        {
            int valid = 0, retried = 0, maxAttempts = 0;
            var totals = new SortedDictionary<int, int>();
            var mains = new SortedDictionary<int, int>();
            var types = new Dictionary<RoomType, int>();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < count; i++)
            {
                GenerationResult r = DungeonGenerator.Generate(_seed + i, Config);
                if (r.IsValid) valid++;
                if (r.Attempts > 1) retried++;
                maxAttempts = Mathf.Max(maxAttempts, r.Attempts);
                Inc(totals, r.Graph.Count);
                Inc(mains, r.Graph.MainPath.Count);
                foreach (RoomNode n in r.Graph.Rooms) types[n.Type] = (types.TryGetValue(n.Type, out int v) ? v : 0) + 1;
            }
            sw.Stop();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Hợp lệ: {valid}/{count} ({100f * valid / count:0.0}%) · phải sinh lại: {retried} seed · nhiều nhất {maxAttempts} lần");
            sb.AppendLine($"Tổng {sw.Elapsed.TotalMilliseconds:0} ms · trung bình {sw.Elapsed.TotalMilliseconds / count:0.000} ms/tầng");
            sb.Append("Số phòng: "); foreach (var kv in totals) sb.Append($"{kv.Key}→{kv.Value}  "); sb.AppendLine();
            sb.Append("Đường chính: "); foreach (var kv in mains) sb.Append($"{kv.Key}→{kv.Value}  "); sb.AppendLine();
            sb.Append("Loại phòng: "); foreach (var kv in types) sb.Append($"{kv.Key} {kv.Value}  ");
            _batchReport = sb.ToString();
            UnityEngine.Debug.Log("[Dungeon Preview] " + _batchReport);

            static void Inc(SortedDictionary<int, int> d, int k) => d[k] = (d.TryGetValue(k, out int v) ? v : 0) + 1;
        }

        public static Color ColorOf(RoomType t) => t switch
        {
            RoomType.Start => new Color(0.45f, 0.85f, 0.45f),
            RoomType.Combat => new Color(0.75f, 0.75f, 0.78f),
            RoomType.Elite => new Color(0.95f, 0.55f, 0.2f),
            RoomType.Boss => new Color(0.9f, 0.25f, 0.25f),
            RoomType.Chest => new Color(0.95f, 0.85f, 0.3f),
            RoomType.Shop => new Color(0.35f, 0.65f, 0.95f),
            RoomType.Spring => new Color(0.4f, 0.9f, 0.9f),
            RoomType.Event => new Color(0.75f, 0.5f, 0.9f),
            _ => Color.white,
        };

        public static string ShortName(RoomType t) => t switch
        {
            RoomType.Start => "S",
            RoomType.Combat => "C",
            RoomType.Elite => "E",
            RoomType.Boss => "B",
            RoomType.Chest => "R",
            RoomType.Shop => "$",
            RoomType.Spring => "~",
            RoomType.Event => "?",
            _ => "",
        };
    }
}
