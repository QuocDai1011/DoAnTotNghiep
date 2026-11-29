using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MushroomHollow.Gameplay.Meta
{
    /// <summary>Tóm tắt một khe lưu cho màn chọn khe (không nạp vào game).</summary>
    public readonly struct SlotInfo
    {
        public readonly int Slot;
        public readonly bool Exists;
        public readonly bool FromBackup;
        public readonly MetaSave Data;

        public SlotInfo(int slot, bool exists, bool fromBackup, MetaSave data)
        {
            Slot = slot; Exists = exists; FromBackup = fromBackup; Data = data;
        }
    }

    /// <summary>
    /// SaveService (TDD mục 8, T15): 3 khe lưu JSON (Newtonsoft) trong persistentDataPath: slot1.json … slot3.json.
    /// - Ghi an toàn: ghi slotN.tmp → chép slotN.json cũ thành slotN.bak → đổi tên .tmp đè .json (mất điện giữa chừng vẫn còn bản cũ).
    /// - Đọc: file chính hỏng / không đọc được thì dùng slotN.bak.
    /// - Có trường Version và <see cref="Migrate"/> nâng file cũ lên cấu trúc mới (v1 = meta.json của T14 → v2).
    /// - Lần đầu dùng khe 1 mà còn meta.json của T14 thì nhập tiến trình đó vào khe 1.
    /// </summary>
    public sealed class SaveService : IMetaStore
    {
        public const int SlotCount = 3;
        public const string LegacyFileName = "meta.json";

        private static readonly JsonSerializerSettings Settings = new()
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        private readonly string _directory;

        public int Slot { get; }
        /// <summary>Lần đọc gần nhất phải dùng bản .bak (file chính hỏng).</summary>
        public bool LoadedFromBackup { get; private set; }

        public SaveService(int slot, string directory = null)
        {
            Slot = Mathf.Clamp(slot, 1, SlotCount);
            _directory = directory;
        }

        public string Directory => string.IsNullOrEmpty(_directory) ? Application.persistentDataPath : _directory;
        public string MainPath => Path.Combine(Directory, $"slot{Slot}.json");
        public string TmpPath => MainPath.Replace(".json", ".tmp");
        public string BakPath => MainPath.Replace(".json", ".bak");
        public bool Exists => File.Exists(MainPath) || File.Exists(BakPath);

        public MetaSave Load()
        {
            LoadedFromBackup = false;
            if (TryRead(MainPath, out MetaSave data)) return data;
            if (File.Exists(MainPath)) Debug.LogWarning($"[SaveService] slot{Slot}.json hỏng, dùng bản sao lưu .bak");
            if (TryRead(BakPath, out data)) { LoadedFromBackup = true; return data; }
            // Nhập tiến trình T14 (meta.json) vào khe 1 lần đầu.
            if (Slot == 1 && !File.Exists(MainPath) && TryRead(Path.Combine(Directory, LegacyFileName), out data)) return data;
            return NewSave();
        }

        public void Save(MetaSave data)
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                data.Version = MetaSave.CurrentVersion;
                data.LastSavedUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
                File.WriteAllText(TmpPath, JsonConvert.SerializeObject(data, Settings));
                if (File.Exists(MainPath)) File.Copy(MainPath, BakPath, overwrite: true);
                if (File.Exists(MainPath)) File.Delete(MainPath);
                File.Move(TmpPath, MainPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveService] Không ghi được khe {Slot}: {e.Message}");
            }
        }

        public void Delete()
        {
            foreach (string p in new[] { MainPath, BakPath, TmpPath })
                if (File.Exists(p)) File.Delete(p);
        }

        public SlotInfo Peek()
        {
            bool exists = Exists;
            MetaSave d = exists ? Load() : null;
            return new SlotInfo(Slot, exists, LoadedFromBackup, d);
        }

        private static MetaSave NewSave()
        {
            var d = new MetaSave();
            JsonMetaStore.Normalize(d);
            return d;
        }

        private static bool TryRead(string path, out MetaSave data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                JObject root = JObject.Parse(File.ReadAllText(path));
                data = Migrate(root);
                return data != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Nâng cấu trúc file cũ lên <see cref="MetaSave.CurrentVersion"/> rồi chuyển thành đối tượng.</summary>
        public static MetaSave Migrate(JObject root)
        {
            int version = root.Value<int?>("Version") ?? 1;
            if (version > MetaSave.CurrentVersion)
                Debug.LogWarning($"[SaveService] File lưu phiên bản {version} mới hơn game ({MetaSave.CurrentVersion}); đọc phần tương thích.");
            if (version < 2)
            {
                // v1 → v2: thêm cài đặt mặc định, thời gian chơi, thời điểm lưu.
                root["Settings"] ??= JObject.FromObject(new MetaSettings());
                root["PlayTimeSeconds"] ??= 0f;
                root["LastSavedUtc"] ??= "";
                root["Version"] = 2;
            }
            MetaSave d = root.ToObject<MetaSave>(JsonSerializer.Create(Settings));
            if (d == null) return null;
            JsonMetaStore.Normalize(d);
            d.Settings ??= new MetaSettings();
            d.LastSavedUtc ??= "";
            d.Version = MetaSave.CurrentVersion;
            return d;
        }
    }
}
