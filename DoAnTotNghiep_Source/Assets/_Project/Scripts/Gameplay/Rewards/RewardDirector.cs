using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Items;
using UnityEngine;

namespace MushroomHollow.Gameplay.Rewards
{
    /// <summary>
    /// Điều phối phần thưởng trong tầng:
    /// - Quái chết rơi 1–5 Hạt Vàng (theo EnemyDefinition) và 10% quả máu nhỏ.
    /// - Dọn sạch phòng chiến đấu → quả cầu thưởng giữa phòng (30% phước lành / 70% vật phẩm);
    ///   Tinh anh và Boss: vật phẩm từ Hiếm trở lên. Phòng Rương: quả cầu 3 vật phẩm khi bước vào.
    /// Phần thưởng sinh theo LootSeed của phòng (cùng seed → cùng phần thưởng). Không có FloorManager
    /// (scene thử) thì dùng seed theo vị trí phòng.
    /// </summary>
    public sealed class RewardDirector : MonoBehaviour
    {
        [SerializeField] private RewardOrb _orbPrefab;
        [SerializeField] private Pickup _goldPrefab;
        [SerializeField] private Pickup _healthPrefab;
        [SerializeField, Range(0f, 1f)] private float _healthDropChance = 0.1f;
        [SerializeField] private FloorManager _floor;
        [SerializeField] private int _fallbackSeed = 777;

        private readonly HashSet<Object> _rewarded = new();

        private void Awake()
        {
            if (_floor == null) _floor = GetComponent<FloorManager>();
            if (_orbPrefab != null) PoolService.Prewarm(_orbPrefab.gameObject, 2);
            if (_goldPrefab != null) PoolService.Prewarm(_goldPrefab.gameObject, 30);
            if (_healthPrefab != null) PoolService.Prewarm(_healthPrefab.gameObject, 3);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<HealthDied>(OnDied);
            EventBus.Subscribe<RoomCleared>(OnRoomCleared);
            EventBus.Subscribe<RoomEntered>(OnRoomEntered);
            EventBus.Subscribe<FloorBuilt>(OnFloorBuilt);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HealthDied>(OnDied);
            EventBus.Unsubscribe<RoomCleared>(OnRoomCleared);
            EventBus.Unsubscribe<RoomEntered>(OnRoomEntered);
            EventBus.Unsubscribe<FloorBuilt>(OnFloorBuilt);
        }

        private void OnFloorBuilt(FloorBuilt _) => _rewarded.Clear();

        // ---------- Đồ rơi từ quái ----------
        private void OnDied(HealthDied e)
        {
            if (e.Target == null || e.Target.Team != Team.Enemy || !e.Target.TryGetComponent(out EnemyBrain brain) || brain.Definition == null) return;
            Vector3 pos = e.Target.transform.position;
            Vector2Int range = brain.Definition.GoldDrop;
            int coins = CombatRandom.Rng.Range(range.x, range.y + 1);
            if (e.Target.TryGetComponent(out EliteModifier _)) coins = coins * 3 + 3; // tinh anh rơi nhiều Hạt Vàng hơn
            for (int i = 0; i < coins; i++) Drop(_goldPrefab, pos, 1);
            float healthChance = _healthDropChance + PlayerBonus(Stats.StatType.HealthDropBonus); // Cỏ Bốn Lá
            if (_healthPrefab != null && CombatRandom.Rng.Chance(healthChance)) Drop(_healthPrefab, pos, 1);
        }

        private void Drop(Pickup prefab, Vector3 at, int value)
        {
            if (prefab == null) return;
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(1.5f, 3.5f);
            Pickup p = PoolService.Spawn(prefab, at + Vector3.up * 0.3f, Quaternion.identity);
            p.Launch(value, new Vector3(r.x, 0f, r.y));
        }

        // ---------- Quả cầu thưởng ----------
        private void OnRoomCleared(RoomCleared e)
        {
            Pickup.AttractAllGold();
            if (e.Room == null) return;
            RoomInstance room = e.Room.GetComponentInParent<RoomInstance>();
            RoomType type = room != null && room.Node != null ? room.Node.Type : RoomType.Combat;
            Object key = room != null ? room : e.Room;
            if (!_rewarded.Add(key)) return;

            Vector3 center = (room != null ? room.transform.position : e.Room.transform.position);
            if (type == RoomType.Boss) center += new Vector3(0f, 0f, -3f); // tránh chồng lên cổng xuống tầng
            bool forceItem = type == RoomType.Elite || type == RoomType.Boss;
            ItemRarity min = forceItem ? ItemRarity.Rare : ItemRarity.Common;
            SpawnOrb(center, SeedFor(room, e.Room.transform.position), allowBoon: !forceItem, min);
        }

        private void OnRoomEntered(RoomEntered e)
        {
            RoomInstance room = e.Room;
            if (room == null || room.Node == null || room.Node.Type != RoomType.Chest || !_rewarded.Add(room)) return;
            // Rương (GDD mục 7): 20–40 Hạt Vàng (mỗi hạt 5) + chọn 1 trong 3 vật phẩm.
            var goldRng = new SeededRandom(SeedHash.Combine(SeedFor(room, room.transform.position), 11));
            int gold = goldRng.Range(20, 41);
            for (int g = gold; g > 0; g -= 5) Drop(_goldPrefab, room.transform.position + new Vector3(0f, 0f, -0.5f), Mathf.Min(5, g));
            SpawnOrb(room.transform.position + new Vector3(0f, 0f, -1.8f), SeedFor(room, room.transform.position), allowBoon: false, ItemRarity.Common);
        }

        private int SeedFor(RoomInstance room, Vector3 position)
        {
            if (_floor != null && _floor.Run != null && room != null && room.Node != null) return _floor.Run.LootSeed(_floor.Floor, room.Node.Id);
            return SeedHash.Combine(_fallbackSeed, Mathf.RoundToInt(position.x) * 73856093 ^ Mathf.RoundToInt(position.z) * 19349663);
        }

        /// <summary>Sinh quả cầu thưởng cho người chơi đầu tiên (co-op T18: mỗi người một bảng riêng).</summary>
        public RewardOrb SpawnOrb(Vector3 position, int seed, bool allowBoon, ItemRarity minRarity)
        {
            if (_orbPrefab == null || CombatRegistry.LocalPlayer == null) return null;
            GameDatabase db = GameDatabase.Instance;
            if (db == null) { Debug.LogError("[RewardDirector] Thiếu Resources/GameDatabase."); return null; }

            Health player = CombatRegistry.LocalPlayer;
            var inventory = player.GetComponent<Inventory>();
            var boons = player.GetComponent<BoonCollection>();
            ClassDefinition cls = player.TryGetComponent(out PlayerClass pc) ? pc.Current : null;

            var rng = new SeededRandom(seed);
            bool boonsAvailable = allowBoon && boons != null && RewardRoller.AvailableBoons(db.Boons, cls, boons.LevelOf).Count > 0;
            RewardKind kind = RewardRoller.RollKind(rng, boonsAvailable);
            List<RewardOffer> offers = kind == RewardKind.Boon
                ? RewardRoller.RollBoons(rng, db.Boons, cls, boons.LevelOf)
                : RewardRoller.RollItems(rng, Meta.MetaProgress.AvailableItems(db.Items), it => inventory != null ? inventory.StacksOf(it) : 0, minRarity);
            if (offers.Count == 0) return null;

            RewardOrb orb = PoolService.Spawn(_orbPrefab, position, Quaternion.identity);
            orb.Setup(kind, offers);
            return orb;
        }

        private static float PlayerBonus(Stats.StatType type)
        {
            Health local = CombatRegistry.LocalPlayer;
            if (local == null) return 0f;
            return local.TryGetComponent(out Stats.PlayerStats ps) ? ps.Sheet.Bonus(type) : 0f;
        }
    }
}
