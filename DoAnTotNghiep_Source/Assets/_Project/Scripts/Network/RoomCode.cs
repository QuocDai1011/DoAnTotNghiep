using System.Text;

namespace MushroomHollow.Network
{
    /// <summary>
    /// Mã phòng co-op 6 ký tự, dùng thẳng làm SessionName của Fusion (Lộ trình 3.5). Bỏ các ký tự dễ nhầm (0/O, 1/I/L)
    /// để đọc cho bạn qua điện thoại không sai. Hàm thuần, test EditMode gọi trực tiếp.
    /// </summary>
    public static class RoomCode
    {
        public const int Length = 6;
        public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        public static string Generate(System.Random rng)
        {
            var sb = new StringBuilder(Length);
            for (int i = 0; i < Length; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
            return sb.ToString();
        }

        /// <summary>Chuẩn hóa chữ người chơi gõ: bỏ khoảng trắng và gạch nối, viết hoa. Kiểm tra hợp lệ bằng <see cref="IsValid"/>.</summary>
        public static string Normalize(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var sb = new StringBuilder(input.Length);
            foreach (char raw in input)
            {
                char c = char.ToUpperInvariant(raw);
                if (c == ' ' || c == '-' || c == '_') continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static bool IsValid(string code)
        {
            if (code == null || code.Length != Length) return false;
            foreach (char c in code) if (Alphabet.IndexOf(c) < 0) return false;
            return true;
        }
    }
}
