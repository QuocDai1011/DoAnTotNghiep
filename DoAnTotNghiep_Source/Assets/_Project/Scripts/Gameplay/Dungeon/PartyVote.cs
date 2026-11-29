using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>
    /// "Phiếu" của nhân vật cục bộ cho luật cửa co-op (Lộ trình T18): đang đứng ở cửa nào / ở cổng xuống tầng.
    /// Cửa và cổng gọi <see cref="Request"/> mỗi khung hình khi người chơi đứng trong vùng; tầng Network gửi phiếu lên,
    /// Master đếm: cả đội cùng đứng 2 s hoặc một người đứng 10 s → kéo cả đội qua.
    /// Mã: &gt; 0 = cửa (id phòng × 8 + hướng + 1), <see cref="Portal"/> = cổng xuống tầng, 0 = không.
    /// </summary>
    public static class PartyVote
    {
        public const int Portal = -1;
        public const float TeamSeconds = 2f;
        public const float SoloSeconds = 10f;

        private static int s_code;
        private static int s_frame = -10;

        public static void Request(int code)
        {
            s_code = code;
            s_frame = Time.frameCount;
        }

        /// <summary>Phiếu của khung hình này hoặc khung trước (0 nếu không đứng ở cửa nào).</summary>
        public static int Current => Time.frameCount - s_frame <= 1 ? s_code : 0;

        public static int DoorCode(int roomId, DoorMask dir) => roomId * 8 + DirIndex(dir) + 1;

        public static bool TryDecodeDoor(int code, out int roomId, out DoorMask dir)
        {
            roomId = 0;
            dir = DoorMask.None;
            if (code <= 0) return false;
            roomId = (code - 1) / 8;
            int i = (code - 1) % 8;
            if (i > 3) return false;
            dir = (DoorMask)(1 << i);
            return true;
        }

        private static int DirIndex(DoorMask d) => d switch
        {
            DoorMask.North => 0,
            DoorMask.East => 1,
            DoorMask.South => 2,
            _ => 3,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { s_code = 0; s_frame = -10; }
    }
}
