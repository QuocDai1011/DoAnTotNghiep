namespace MushroomHollow.Core
{
    /// <summary>
    /// Trộn nhiều số nguyên thành một seed con xác định (TDD mục 6, "Seed cho từng phần").
    /// Ví dụ: FloorSeed(floor) = SeedHash.Combine(runSeed, floor, 1).
    /// Đổi cách rơi vật phẩm (salt 3) không làm bản đồ (salt 1) thay đổi theo.
    /// </summary>
    public static class SeedHash
    {
        public static int Combine(int a, int b)
        {
            unchecked
            {
                uint h = Mix(0x2545F491u ^ (uint)a);
                h = Mix(h ^ (uint)b);
                return (int)h;
            }
        }

        public static int Combine(int a, int b, int c)
        {
            unchecked
            {
                uint h = Mix(0x2545F491u ^ (uint)a);
                h = Mix(h ^ (uint)b);
                h = Mix(h ^ (uint)c);
                return (int)h;
            }
        }

        // Bước trộn cuối của MurmurHash3 (fmix32), cộng thêm hằng số để giá trị 0 không cho ra 0.
        private static uint Mix(uint h)
        {
            unchecked
            {
                h += 0x9E3779B9u;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
