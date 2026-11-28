using MushroomHollow.Data;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>
    /// Biểu tượng tạm trên cửa cho biết phòng phía sau chứa gì (GDD mục 6): khối pha lê xoay, màu theo loại phòng,
    /// dùng chung bảng màu với cửa sổ Dungeon Preview. T10 sẽ thay bằng icon thật trên HUD/minimap.
    /// </summary>
    public sealed class RoomIcon : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Renderer _renderer;
        [SerializeField] private float _spin = 90f;
        [SerializeField] private float _bob = 0.15f;

        private MaterialPropertyBlock _block;
        private Vector3 _basePos;

        public RoomType? Shown { get; private set; }

        private void Awake()
        {
            if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
            _basePos = transform.localPosition;
        }

        public void Show(RoomType type)
        {
            Shown = type;
            gameObject.SetActive(true);
            if (_renderer == null) return;
            Color c = ColorOf(type);
            _block ??= new MaterialPropertyBlock();
            _block.SetColor(BaseColorId, c);
            _block.SetColor(EmissionId, c * 1.5f);
            _renderer.SetPropertyBlock(_block);
            transform.localScale = Vector3.one * (type == RoomType.Boss ? 0.9f : 0.6f);
        }

        public void Hide()
        {
            Shown = null;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            transform.Rotate(0f, _spin * Time.deltaTime, 0f, Space.World);
            transform.localPosition = _basePos + Vector3.up * (Mathf.Sin(Time.time * 2f) * _bob);
        }

        /// <summary>Bảng màu loại phòng (dùng chung với Dungeon Preview).</summary>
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
    }
}
