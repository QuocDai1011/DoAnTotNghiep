using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Items;
using UnityEngine;

namespace MushroomHollow.Gameplay.Meta
{
    /// <summary>Một nhiệm vụ vừa hoàn thành (UI hiện thông báo).</summary>
    public readonly struct QuestCompleted : IEvent
    {
        public readonly QuestTemplate Quest;
        public QuestCompleted(QuestTemplate quest) => Quest = quest;
    }

    /// <summary>
    /// Tiến trình vĩnh viễn (T14): Bào Tử, nâng cấp ở làng, vật phẩm mở khóa, nhiệm vụ, bộ đếm, cốt truyện.
    /// Dịch vụ tĩnh, nạp lười từ <see cref="IMetaStore"/> (mặc định file JSON). Co-op (T17): mỗi người giữ file của mình.
    /// </summary>
    public static class MetaProgress
    {
        private static IMetaStore s_store;
        private static MetaSave s_data;
        private static float s_playStamp;

        public static event Action Changed;

        /// <summary>Khe lưu đang chơi (1–3, chọn ở MainMenu). Bấm Play thẳng ở Village/Dungeon thì dùng khe 1.</summary>
        public static int CurrentSlot { get; private set; } = 1;

        public static IMetaStore Store => s_store ??= new SaveService(CurrentSlot);

        /// <summary>Chọn khe lưu (MainMenu); dữ liệu nạp lại từ khe đó.</summary>
        public static void UseSlot(int slot)
        {
            CurrentSlot = Mathf.Clamp(slot, 1, SaveService.SlotCount);
            s_store = new SaveService(CurrentSlot);
            s_data = null;
            Notify();
        }

        public static MetaSave Data
        {
            get
            {
                if (s_data == null)
                {
                    s_data = Store.Load() ?? new MetaSave();
                    JsonMetaStore.Normalize(s_data);
                    s_data.Settings ??= new MetaSettings();
                    QuestCatalog.EnsureActive(s_data);
                    s_playStamp = Time.realtimeSinceStartup;
                }
                return s_data;
            }
        }

        /// <summary>Đổi nơi lưu (test dùng <see cref="MemoryMetaStore"/>); dữ liệu nạp lại lần truy cập kế tiếp.</summary>
        public static void UseStore(IMetaStore store)
        {
            s_store = store;
            s_data = null;
        }

        /// <summary>Lưu (TDD: hết run, mua nâng cấp, xong nhiệm vụ, thoát game). Cộng dồn thời gian chơi từ lần lưu trước.</summary>
        public static void Save()
        {
            MetaSave d = Data;
            float now = Time.realtimeSinceStartup;
            d.PlayTimeSeconds += Mathf.Max(0f, now - s_playStamp);
            s_playStamp = now;
            Store.Save(d);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookQuit()
        {
            Application.quitting -= SaveOnQuit;
            Application.quitting += SaveOnQuit;
        }

        private static void SaveOnQuit()
        {
            if (s_data != null && !(s_store is MemoryMetaStore)) Save();
        }

        private static void Notify() => Changed?.Invoke();

        // ---------- Bào Tử ----------
        public static int Spores => Data.Spores;

        public static float SporeMultiplier => 1f + UpgradeCatalog.SporeBonusPerLevel * Level(UpgradeCatalog.SporeBonus);

        /// <summary>Cộng Bào Tử mang về sau run (đã nhân Phúc Lành Của Rêu). Trả về lượng thực nhận.</summary>
        public static int AddSpores(int raw)
        {
            if (raw <= 0) return 0;
            int gained = Mathf.RoundToInt(raw * SporeMultiplier);
            Data.Spores += gained;
            Data.SporesLifetime += gained;
            Notify();
            return gained;
        }

        public static bool TrySpend(int cost)
        {
            if (cost < 0 || Data.Spores < cost) return false;
            Data.Spores -= cost;
            Notify();
            return true;
        }

        // ---------- Nâng cấp ----------
        public static int Level(string upgradeId) => Data.Upgrades.TryGetValue(upgradeId, out int l) ? l : 0;

        /// <summary>Giá cấp kế tiếp, -1 nếu đã tối đa.</summary>
        public static int NextCost(string upgradeId)
        {
            UpgradeDef def = UpgradeCatalog.Find(upgradeId);
            return def == null ? -1 : def.CostFor(Level(upgradeId));
        }

        public static bool TryBuyUpgrade(string upgradeId)
        {
            int cost = NextCost(upgradeId);
            if (cost < 0 || !TrySpend(cost)) return false;
            Data.Upgrades[upgradeId] = Level(upgradeId) + 1;
            Save();
            Notify();
            return true;
        }

        // ---------- Vật phẩm mở khóa (Cô Bán Thuốc) ----------
        public static bool IsItemAvailable(ItemDefinition item) =>
            item != null && (item.UnlockedByDefault || Data.UnlockedItems.Contains(item.Id));

        public static bool TryUnlockItem(ItemDefinition item)
        {
            if (item == null || IsItemAvailable(item) || !TrySpend(item.UnlockCost)) return false;
            Data.UnlockedItems.Add(item.Id);
            Save();
            Notify();
            return true;
        }

        /// <summary>Lọc danh sách vật phẩm chỉ còn những món đã có trong "kho" (rơi ra / bán được trong run).</summary>
        public static List<ItemDefinition> AvailableItems(IReadOnlyList<ItemDefinition> all)
        {
            var list = new List<ItemDefinition>(all?.Count ?? 0);
            if (all != null) foreach (ItemDefinition it in all) if (IsItemAvailable(it)) list.Add(it);
            return list;
        }

        // ---------- Bộ đếm, cờ, nhiệm vụ ----------
        public static int Get(string key) => Data.Counters.TryGetValue(key, out int v) ? v : 0;

        public static void Count(string key, int amount = 1)
        {
            Data.Counters[key] = Get(key) + amount;
        }

        public static void SetMax(string key, int value)
        {
            if (value > Get(key)) Data.Counters[key] = value;
        }

        public static bool HasFlag(string flag) => Data.Flags.Contains(flag);

        public static bool SetFlag(string flag)
        {
            if (HasFlag(flag)) return false;
            Data.Flags.Add(flag);
            return true;
        }

        public static void RecordQuest(QuestKind kind, string key, int amount, bool absolute = false)
        {
            List<QuestTemplate> done = QuestCatalog.Record(Data, kind, key, amount, absolute);
            if (done.Count == 0) return;
            foreach (QuestTemplate q in done) EventBus.Publish(new QuestCompleted(q));
            Save(); // thưởng nhiệm vụ vào kho ngay, không mất khi gục ngã
            Notify();
        }

        public static string SelectedClassId
        {
            get => Data.SelectedClassId;
            set { Data.SelectedClassId = value ?? ""; Save(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Giữ store do test cài; chỉ nạp lại dữ liệu khi vào Play Mode.
            s_data = null;
            Changed = null;
        }
    }
}
