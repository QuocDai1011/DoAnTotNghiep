using MushroomHollow.Data;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>
    /// Một khe cửa trên tường phòng mẫu. Khi ghép tầng:
    /// - Cửa được dùng: mở khe, bật <see cref="_gate"/> (chắn lối) lúc đang đánh, hiện biểu tượng phòng phía sau khi dọn xong.
    /// - Cửa không dùng: bật <see cref="_wallPlug"/> (tường chắn), coi như không có cửa.
    /// </summary>
    public sealed class DoorSocket : MonoBehaviour
    {
        [SerializeField] private DoorMask _direction = DoorMask.North;
        [SerializeField] private GameObject _wallPlug;
        [SerializeField] private GameObject _gate;
        [SerializeField] private RoomIcon _icon;

        public DoorMask Direction => _direction;
        public bool IsUsed { get; private set; }
        public GameObject Gate => _gate;
        /// <summary>Điểm giữa khe cửa, sát mép ngoài tường (hành lang bắt đầu từ đây).</summary>
        public Vector3 Doorway => transform.position;

        public void Configure(bool used)
        {
            IsUsed = used;
            if (_wallPlug != null) _wallPlug.SetActive(!used);
            if (_gate != null) _gate.SetActive(false);
            if (_icon != null) _icon.Hide();
        }

        public void ShowIcon(RoomType type)
        {
            if (IsUsed && _icon != null) _icon.Show(type);
        }
    }
}
