using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Feedback
{
    /// <summary>
    /// Nháy trắng 0,1 s khi trúng đòn (GDD mục 10). Dùng MaterialPropertyBlock nên không tạo
    /// material mới; hết nháy thì xóa block để renderer quay lại SRP Batcher.
    /// Tính thời gian theo thời gian thực để vẫn thấy nháy trong lúc hit-stop.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HitFlash : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Để trống: lấy mọi Renderer con (trừ TrailRenderer/ParticleSystem).")]
        [SerializeField] private Renderer[] _renderers;
        [Tooltip("Nhân với màu gốc của material. Model có texture cần giá trị HDR > 1 để thấy sáng bừng.")]
        [ColorUsage(false, true)]
        [SerializeField] private Color _flashColor = new(3f, 3f, 3f, 1f);
        [SerializeField, Min(0.01f)] private float _duration = 0.1f;

        private Health _health;
        private MaterialPropertyBlock _block;
        private float _endRealtime;
        private bool _flashing;

        private void Awake()
        {
            _health = GetComponent<Health>();
            if (_renderers == null || _renderers.Length == 0) _renderers = CollectRenderers();
            _block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (_health != null) _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
            Restore();
        }

        private void OnDamaged(Health health, in DamageInfo info, in DamageResult result)
        {
            if (result.Amount > 0 && !info.Has(DamageFlags.NoHitReaction)) Flash();
        }

        /// <summary>Lấy lại danh sách renderer (đổi model khi đổi lớp).</summary>
        public void RefreshRenderers()
        {
            Restore();
            _renderers = CollectRenderers();
        }

        public void Flash()
        {
            _block.Clear();
            _block.SetColor(BaseColorId, _flashColor);
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(_block);
            _endRealtime = Time.unscaledTime + _duration;
            _flashing = true;
        }

        private void Update()
        {
            if (_flashing && Time.unscaledTime >= _endRealtime) Restore();
        }

        private void Restore()
        {
            if (!_flashing) return;
            _flashing = false;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(null);
        }

        private Renderer[] CollectRenderers()
        {
            var all = GetComponentsInChildren<Renderer>(true);
            int n = 0;
            foreach (var r in all) if (r is MeshRenderer || r is SkinnedMeshRenderer) n++;
            var result = new Renderer[n];
            n = 0;
            foreach (var r in all) if (r is MeshRenderer || r is SkinnedMeshRenderer) result[n++] = r;
            return result;
        }
    }
}
