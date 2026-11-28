using MushroomHollow.Core;
using TMPro;
using UnityEngine;

namespace MushroomHollow.UI.Feedback
{
    /// <summary>
    /// Một con số sát thương bay lên trong không gian 3D (GDD mục 10): bật to rồi nhỏ lại,
    /// bay lên ~1,2 m, mờ dần, rồi tự trả về pool. Luôn quay mặt về camera.
    /// SetText dạng định dạng số của TMP không tạo chuỗi mới → không cấp phát bộ nhớ khi chiến đấu.
    /// </summary>
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class DamageNumber : MonoBehaviour, IPoolable
    {
        [SerializeField] private float _lifetime = 0.75f;
        [SerializeField] private float _riseHeight = 1.2f;
        [SerializeField] private float _popScale = 1.35f;

        private TextMeshPro _text;
        private Camera _camera;
        private Vector3 _start;
        private Vector3 _drift;
        private float _age;
        private float _baseScale = 1f;
        private Color _color;

        private void Awake() => _text = GetComponent<TextMeshPro>();

        /// <param name="drift">Lệch ngang để nhiều số không chồng lên nhau.</param>
        public void Play(int amount, Color color, float scale, bool isHeal, Vector3 drift)
        {
            if (isHeal) _text.SetText("+{0}", amount);
            else _text.SetText("{0}", amount);
            Begin(color, scale, drift);
        }

        /// <summary>Hiện chữ thay cho số ("Miễn" khi đánh vào boss đang bất tử...).</summary>
        public void PlayText(string text, Color color, float scale, Vector3 drift)
        {
            _text.SetText(text);
            Begin(color, scale, drift);
        }

        private void Begin(Color color, float scale, Vector3 drift)
        {
            _color = color;
            _text.color = color;
            _baseScale = scale;
            _start = transform.position;
            _drift = drift;
            _age = 0f;
            transform.localScale = Vector3.one * (scale * _popScale);
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / _lifetime);

            float rise = 1f - (1f - t) * (1f - t); // ease out
            transform.position = _start + Vector3.up * (_riseHeight * rise) + _drift * t;

            float pop = t < 0.15f ? Mathf.Lerp(_popScale, 1f, t / 0.15f) : 1f;
            transform.localScale = Vector3.one * (_baseScale * pop);

            Color c = _color;
            c.a = t < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f);
            _text.color = c;

            if (_camera == null) _camera = Camera.main;
            if (_camera != null) transform.rotation = _camera.transform.rotation;

            if (t >= 1f) PoolService.Release(gameObject);
        }

        void IPoolable.OnSpawned() => _age = 0f;
        void IPoolable.OnDespawned() { }
    }
}
