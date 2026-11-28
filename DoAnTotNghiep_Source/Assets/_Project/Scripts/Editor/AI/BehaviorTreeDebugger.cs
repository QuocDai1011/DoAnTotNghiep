using System.Collections.Generic;
using MushroomHollow.Gameplay.AI.BT;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Editor.AI
{
    /// <summary>
    /// Cửa sổ "BT Debugger" (TDD mục 5): khi đang Play, chọn một cây đang chạy (boss), xem toàn bộ nút và tô màu
    /// theo kết quả lần chạy gần nhất: xanh = Success, đỏ = Failure, vàng = Running; nút không được chạy ở lần tick mới nhất bị làm mờ.
    /// Hiển thị thêm Blackboard-like thông tin (thời gian cây, số tick) và hồi chiêu còn lại của nút Cooldown.
    /// </summary>
    public sealed class BehaviorTreeDebugger : EditorWindow
    {
        private int _selected;
        private Vector2 _scroll;
        private GUIStyle _label;

        [MenuItem("Mushroom Hollow/AI/BT Debugger")]
        public static void Open()
        {
            var w = GetWindow<BehaviorTreeDebugger>("BT Debugger");
            w.minSize = new Vector2(420f, 360f);
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying) Repaint();
        }

        private void OnGUI()
        {
            _label ??= new GUIStyle(EditorStyles.label) { richText = true, fontSize = 12 };
            IReadOnlyList<BehaviorTree> trees = BehaviorTree.Active;
            if (!Application.isPlaying || trees.Count == 0)
            {
                EditorGUILayout.HelpBox("Bấm Play và vào phòng Boss để xem cây hành vi đang chạy.", MessageType.Info);
                return;
            }
            var names = new string[trees.Count];
            for (int i = 0; i < trees.Count; i++) names[i] = $"{i}: {trees[i].Owner}";
            _selected = Mathf.Clamp(EditorGUILayout.Popup("Cây", _selected, names), 0, trees.Count - 1);
            BehaviorTree tree = trees[_selected];
            EditorGUILayout.LabelField($"Thời gian cây: {tree.Time:0.0} s · số lần tick: {tree.TickCount}");
            Legend();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            Draw(tree.Root, 0, tree.TickCount);
            EditorGUILayout.EndScrollView();
        }

        private void Draw(BtNode node, int depth, int tick)
        {
            bool current = node.LastTick == tick;
            Color c = node.LastStatus switch
            {
                BtStatus.Success => new Color(0.35f, 0.85f, 0.4f),
                BtStatus.Running => new Color(1f, 0.85f, 0.25f),
                _ => new Color(0.95f, 0.35f, 0.3f),
            };
            if (!current) c = new Color(c.r, c.g, c.b, 0.3f);

            Rect r = EditorGUILayout.GetControlRect(false, 20f);
            r.xMin += depth * 18f;
            EditorGUI.DrawRect(new Rect(r.x, r.y + 3f, 12f, 14f), c);
            string kind = node.GetType().Name.Replace("Node", "");
            string extra = node is Cooldown cd && cd.Remaining > 0f ? $"  <color=#999>(còn {cd.Remaining:0.0} s)</color>" : "";
            string text = current ? $"<b>{node.Name}</b>" : $"<color=#888>{node.Name}</color>";
            GUI.Label(new Rect(r.x + 18f, r.y, r.width - 18f, r.height), $"{text}  <color=#777>[{kind}]</color>{extra}", _label);

            foreach (BtNode child in node.Children) Draw(child, depth + 1, tick);
        }

        private static void Legend()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Swatch(new Color(0.35f, 0.85f, 0.4f), "Success");
                Swatch(new Color(0.95f, 0.35f, 0.3f), "Failure");
                Swatch(new Color(1f, 0.85f, 0.25f), "Running");
                GUILayout.Label("mờ = không chạy ở tick mới nhất", EditorStyles.miniLabel);
            }
        }

        private static void Swatch(Color c, string label)
        {
            Rect r = GUILayoutUtility.GetRect(12f, 12f, GUILayout.Width(12f));
            EditorGUI.DrawRect(r, c);
            GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
        }
    }
}
