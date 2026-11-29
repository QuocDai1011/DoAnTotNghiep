using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MushroomHollow.Gameplay.Run
{
    /// <summary>Tổng kết một lượt chơi (màn Kết thúc run + 1 dòng log CSV).</summary>
    [Serializable]
    public struct RunSummary
    {
        public bool Victory;
        public string ClassId;
        public string ClassName;
        public int RunSeed;
        public int FloorReached;
        public float DurationSeconds;
        public int Kills;
        public int RoomsCleared;
        public int DamageDealt;
        public int DamageTaken;
        public int GoldEarned;
        public int SporesEarned;
        /// <summary>Bào Tử mang về: 100% khi thắng, 60% khi gục ngã (GDD mục 3).</summary>
        public int SporesKept;
        /// <summary>Bào Tử thực cộng vào kho (đã nhân Phúc Lành Của Rêu, T14).</summary>
        public int SporesBanked;
        /// <summary>Tổng Bào Tử trong kho sau run.</summary>
        public int SporesTotal;
        public int Items;
        public int Boons;
        public string CauseOfDeath;
        public string EndedAtUtc;
    }

    /// <summary>
    /// Ghi mỗi run một dòng vào file CSV (TDD mục 12: lớp, tầng đạt, thời gian, nguyên nhân chết...) để cân bằng game
    /// và lấy số liệu cho chương Đánh giá. File nằm ở <see cref="FilePath"/> (persistentDataPath, cả Editor lẫn bản build).
    /// </summary>
    public static class RunLogger
    {
        public const string FileName = "run_log.csv";

        public static readonly string[] Columns =
        {
            "ended_at_utc", "version", "result", "class", "run_seed", "floor", "duration_s", "kills", "rooms_cleared",
            "damage_dealt", "damage_taken", "gold", "spores_earned", "spores_kept", "items", "boons", "cause_of_death",
        };

        /// <summary>Đổi thư mục ghi (test). Rỗng = Application.persistentDataPath.</summary>
        public static string DirectoryOverride { get; set; }

        public static string FilePath => Path.Combine(string.IsNullOrEmpty(DirectoryOverride) ? Application.persistentDataPath : DirectoryOverride, FileName);

        public static string Header => string.Join(",", Columns);

        public static string ToCsvLine(in RunSummary s)
        {
            var inv = CultureInfo.InvariantCulture;
            string[] v =
            {
                s.EndedAtUtc, Application.version, s.Victory ? "victory" : "defeat", s.ClassId, s.RunSeed.ToString(inv),
                s.FloorReached.ToString(inv), s.DurationSeconds.ToString("0.0", inv), s.Kills.ToString(inv), s.RoomsCleared.ToString(inv),
                s.DamageDealt.ToString(inv), s.DamageTaken.ToString(inv), s.GoldEarned.ToString(inv), s.SporesEarned.ToString(inv),
                s.SporesKept.ToString(inv), s.Items.ToString(inv), s.Boons.ToString(inv), s.CauseOfDeath,
            };
            var sb = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(v[i]));
            }
            return sb.ToString();
        }

        /// <summary>Ghi thêm một dòng (tạo file + dòng tiêu đề nếu chưa có). Trả về đường dẫn file, hoặc null nếu lỗi.</summary>
        public static string Append(in RunSummary s)
        {
            try
            {
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                bool exists = File.Exists(path);
                using var w = new StreamWriter(path, append: true, new UTF8Encoding(true));
                if (!exists) w.WriteLine(Header);
                w.WriteLine(ToCsvLine(s));
                return path;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RunLogger] Không ghi được log: " + e.Message);
                return null;
            }
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
