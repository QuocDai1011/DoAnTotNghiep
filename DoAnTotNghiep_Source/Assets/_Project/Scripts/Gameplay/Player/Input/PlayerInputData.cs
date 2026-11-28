using System;
using UnityEngine;

namespace MushroomHollow.Gameplay.Player
{
    /// <summary>Các nút hành động của người chơi (GDD mục 9, bảng phím).</summary>
    [Flags]
    public enum PlayerButtons : ushort
    {
        None = 0,
        Attack = 1 << 0,    // Chuột trái / RT
        Skill = 1 << 1,     // Chuột phải / LT
        Special = 1 << 2,   // Q / RB
        Dash = 1 << 3,      // Space / A
        Interact = 1 << 4,  // E / X
        UsePotion = 1 << 5, // F / Y
        Ping = 1 << 6,      // Chuột giữa / LB
        Map = 1 << 7,       // Tab / View
        Pause = 1 << 8,     // Esc / Menu
    }

    /// <summary>
    /// Ảnh chụp input của MỘT khung hình, đã quy về hệ tọa độ thế giới (TDD mục 2, nguyên tắc 3).
    /// PlayerController chỉ đọc struct này, không biết input đến từ bàn phím, tay cầm hay test,
    /// nhờ vậy logic nhân vật không phụ thuộc thiết bị và camera.
    /// Theo quyết định 1, struct này không được gửi lên mạng.
    /// </summary>
    public struct PlayerInputData
    {
        /// <summary>Hướng di chuyển trên mặt sàn (x, z của thế giới), độ dài 0..1.</summary>
        public Vector2 Move;

        /// <summary>Hướng ngắm trên mặt sàn (x, z của thế giới), đã chuẩn hóa.</summary>
        public Vector2 AimDirection;

        /// <summary>Điểm ngắm trên mặt sàn (dùng cho kỹ năng vùng như Mưa Tên).</summary>
        public Vector3 AimPoint;

        /// <summary>True nếu đang ngắm bằng cần phải tay cầm (dùng cho hỗ trợ ngắm).</summary>
        public bool IsStickAim;

        public PlayerButtons Held;
        public PlayerButtons Pressed;
        public PlayerButtons Released;

        public readonly Vector3 MoveWorld => new Vector3(Move.x, 0f, Move.y);
        public readonly Vector3 AimWorld => new Vector3(AimDirection.x, 0f, AimDirection.y);

        public readonly bool IsHeld(PlayerButtons button) => (Held & button) != 0;
        public readonly bool IsPressed(PlayerButtons button) => (Pressed & button) != 0;
        public readonly bool IsReleased(PlayerButtons button) => (Released & button) != 0;
    }

    /// <summary>Nguồn input cho một nhân vật: bàn phím/tay cầm, script test, hoặc AI thử nghiệm.</summary>
    public interface IPlayerInputSource
    {
        PlayerInputData Current { get; }
    }
}
