using System;
using System.Collections.Generic;

namespace MushroomHollow.Core
{
    /// <summary>
    /// Bộ sinh số ngẫu nhiên có seed, dùng cho MỌI logic gameplay (TDD mục 2, nguyên tắc 4).
    /// Cấm gọi UnityEngine.Random trong gameplay.
    ///
    /// Thuật toán: xoshiro128** (Blackman &amp; Vigna), khởi tạo trạng thái bằng SplitMix32.
    /// Tự cài đặt thay vì bọc System.Random để kết quả được đảm bảo giống hệt nhau
    /// trên mọi máy và mọi runtime (Mono, IL2CPP), điều kiện bắt buộc để co-op chỉ cần gửi seed.
    /// Mọi phép toán chỉ dùng số nguyên; số thực được tạo từ 24 bit nên cũng xác định.
    /// </summary>
    public sealed class SeededRandom
    {
        private uint _s0, _s1, _s2, _s3;

        public int Seed { get; }

        public SeededRandom(int seed)
        {
            Seed = seed;
            uint x = unchecked((uint)seed);
            _s0 = SplitMix32(ref x);
            _s1 = SplitMix32(ref x);
            _s2 = SplitMix32(ref x);
            _s3 = SplitMix32(ref x);
            if ((_s0 | _s1 | _s2 | _s3) == 0) _s0 = 1; // trạng thái toàn 0 là không hợp lệ
        }

        /// <summary>32 bit ngẫu nhiên tiếp theo.</summary>
        public uint NextUInt()
        {
            unchecked
            {
                uint result = RotateLeft(_s1 * 5, 7) * 9;
                uint t = _s1 << 9;
                _s2 ^= _s0;
                _s3 ^= _s1;
                _s1 ^= _s2;
                _s0 ^= _s3;
                _s2 ^= t;
                _s3 = RotateLeft(_s3, 11);
                return result;
            }
        }

        /// <summary>Số thực trong [0, 1).</summary>
        public float Value => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Số nguyên trong [minInclusive, maxExclusive). Nếu max ≤ min thì trả về min.</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint range = unchecked((uint)(maxExclusive - minInclusive));
            return unchecked(minInclusive + (int)NextBounded(range));
        }

        /// <summary>Số thực trong [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * Value;

        /// <summary>Trả về true với xác suất <paramref name="probability"/> (0..1).</summary>
        public bool Chance(float probability) => Value < probability;

        public T Pick<T>(IReadOnlyList<T> items)
        {
            if (items == null || items.Count == 0) throw new ArgumentException("Danh sách rỗng.", nameof(items));
            return items[Range(0, items.Count)];
        }

        /// <summary>Chọn chỉ số theo trọng số. Trọng số ≤ 0 không bao giờ được chọn. Trả về -1 nếu tổng trọng số ≤ 0.</summary>
        public int WeightedIndex(IReadOnlyList<float> weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++) if (weights[i] > 0f) total += weights[i];
            if (total <= 0f) return -1;

            float roll = Value * total;
            int last = -1;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0f) continue;
                last = i;
                if (roll < weights[i]) return i;
                roll -= weights[i];
            }
            return last; // phòng sai số làm tròn
        }

        /// <summary>Chọn phần tử theo trọng số do hàm <paramref name="weight"/> trả về.</summary>
        public T WeightedPick<T>(IReadOnlyList<T> items, Func<T, float> weight)
        {
            if (items == null || items.Count == 0) throw new ArgumentException("Danh sách rỗng.", nameof(items));
            float total = 0f;
            for (int i = 0; i < items.Count; i++) total += Math.Max(0f, weight(items[i]));
            if (total <= 0f) return items[Range(0, items.Count)];

            float roll = Value * total;
            int lastPositive = 0;
            for (int i = 0; i < items.Count; i++)
            {
                float w = Math.Max(0f, weight(items[i]));
                if (w <= 0f) continue;
                lastPositive = i;
                if (roll < w) return items[i];
                roll -= w;
            }
            return items[lastPositive]; // phòng sai số làm tròn, không bao giờ trả phần tử trọng số 0
        }

        /// <summary>Xáo trộn tại chỗ (Fisher–Yates).</summary>
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>
        /// Lấy ngẫu nhiên <paramref name="count"/> phần tử khác nhau từ <paramref name="source"/>,
        /// ghi vào <paramref name="result"/> (được xóa trước). Không sửa <paramref name="source"/>.
        /// </summary>
        public void Sample<T>(IReadOnlyList<T> source, int count, List<T> result)
        {
            result.Clear();
            for (int i = 0; i < source.Count; i++) result.Add(source[i]);
            count = Math.Clamp(count, 0, result.Count);
            for (int i = 0; i < count; i++)
            {
                int j = Range(i, result.Count);
                (result[i], result[j]) = (result[j], result[i]);
            }
            result.RemoveRange(count, result.Count - count);
        }

        private uint NextBounded(uint range)
        {
            // Phương pháp của Lemire: không lệch phân phối, gần như không cần vòng lặp.
            ulong m = (ulong)NextUInt() * range;
            uint low = unchecked((uint)m);
            if (low < range)
            {
                uint threshold = unchecked(0u - range) % range;
                while (low < threshold)
                {
                    m = (ulong)NextUInt() * range;
                    low = unchecked((uint)m);
                }
            }
            return (uint)(m >> 32);
        }

        private static uint RotateLeft(uint x, int k) => (x << k) | (x >> (32 - k));

        private static uint SplitMix32(ref uint x)
        {
            unchecked
            {
                uint z = x += 0x9E3779B9u;
                z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
                z = (z ^ (z >> 13)) * 0xC2B2AE35u;
                return z ^ (z >> 16);
            }
        }
    }
}
