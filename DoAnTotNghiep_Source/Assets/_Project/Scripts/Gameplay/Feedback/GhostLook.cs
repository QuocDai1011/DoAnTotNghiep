using System.Collections.Generic;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Hình dạng hồn ma (co-op T18): tạm thay vật liệu của mọi renderer bằng vật liệu trong suốt, trả lại khi hồi sinh.
    /// Dùng cho cả nhân vật cục bộ lẫn bản sao ở máy khác.
    /// </summary>
    public sealed class GhostLook : MonoBehaviour
    {
        private readonly List<(Renderer renderer, Material[] materials)> _saved = new();

        public bool IsApplied => _saved.Count > 0;

        public void Apply(Material ghost)
        {
            if (ghost == null || IsApplied) return;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                _saved.Add((r, r.sharedMaterials));
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghost;
                r.sharedMaterials = mats;
            }
        }

        public void Clear()
        {
            foreach (var (r, mats) in _saved) if (r != null) r.sharedMaterials = mats;
            _saved.Clear();
        }

        private void OnDisable() => Clear();
    }
}
