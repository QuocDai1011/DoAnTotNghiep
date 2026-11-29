using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace MushroomHollow.Gameplay.Meta
{
    /// <summary>Nơi đọc/ghi tiến trình vĩnh viễn. T15: SaveService (3 khe, tmp/bak, migration) cài giao diện này.</summary>
    public interface IMetaStore
    {
        MetaSave Load();
        void Save(MetaSave data);
    }

    /// <summary>
    /// Bản T14 (chốt 29/11/2026): một file JSON (Newtonsoft) ở persistentDataPath/meta.json. Ghi ra file tạm rồi thay file thật
    /// để tắt game giữa chừng không làm hỏng file. File hỏng / không đọc được thì bắt đầu tiến trình mới (có cảnh báo).
    /// </summary>
    public sealed class JsonMetaStore : IMetaStore
    {
        public const string FileName = "meta.json";

        private readonly string _directory;

        public JsonMetaStore(string directory = null) => _directory = directory;

        public string FilePath => Path.Combine(string.IsNullOrEmpty(_directory) ? Application.persistentDataPath : _directory, FileName);

        private static readonly JsonSerializerSettings Settings = new()
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        public MetaSave Load()
        {
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) return new MetaSave();
                MetaSave data = JsonConvert.DeserializeObject<MetaSave>(File.ReadAllText(path), Settings) ?? new MetaSave();
                Normalize(data);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MetaStore] Không đọc được tiến trình, bắt đầu mới: " + e.Message);
                return new MetaSave();
            }
        }

        public void Save(MetaSave data)
        {
            try
            {
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(data, Settings));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MetaStore] Không ghi được tiến trình: " + e.Message);
            }
        }

        /// <summary>Bổ sung các danh sách rỗng (file cũ thiếu trường).</summary>
        public static void Normalize(MetaSave d)
        {
            d.Upgrades ??= new();
            d.UnlockedItems ??= new();
            d.Quests ??= new();
            d.Counters ??= new();
            d.Flags ??= new();
            d.SelectedClassId ??= "";
        }
    }

    /// <summary>Không ghi đĩa (test, chạy thử không muốn đụng file lưu).</summary>
    public sealed class MemoryMetaStore : IMetaStore
    {
        public MetaSave Data = new();
        public int Saves;
        public MetaSave Load() => Data;
        public void Save(MetaSave data) { Data = data; Saves++; }
    }
}
