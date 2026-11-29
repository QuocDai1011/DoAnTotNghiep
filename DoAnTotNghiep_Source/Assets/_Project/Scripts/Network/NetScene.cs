using MushroomHollow.Gameplay.Dungeon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Network
{
    /// <summary>
    /// "Khóa" nơi người chơi đang đứng: scene + tầng (làng = 0). Chỉ hiện bản sao của người chơi cùng khóa,
    /// và chỉ dùng ảnh chụp phòng khi Master ở cùng tầng.
    /// </summary>
    public static class NetScene
    {
        private static FloorManager s_floor;
        private static int s_floorScene = -1;

        public static FloorManager Floor
        {
            get
            {
                Scene scene = SceneManager.GetActiveScene();
                if (s_floor == null || s_floorScene != scene.handle)
                {
                    s_floor = Object.FindAnyObjectByType<FloorManager>();
                    s_floorScene = scene.handle;
                }
                return s_floor;
            }
        }

        public static int CurrentKey
        {
            get
            {
                int build = SceneManager.GetActiveScene().buildIndex;
                FloorManager f = Floor;
                return (build + 1) * 16 + (f != null ? f.Floor : 0);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { s_floor = null; s_floorScene = -1; }
    }
}
