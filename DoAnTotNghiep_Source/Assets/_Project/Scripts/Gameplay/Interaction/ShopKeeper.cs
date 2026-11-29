using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Rewards;
using UnityEngine;

namespace MushroomHollow.Gameplay.Interaction
{
    /// <summary>
    /// Cửa hàng trong run (GDD mục 7): 5 ô theo LootSeed của phòng – 1 quả máu lớn (hồi 40%, 40 vàng), 2 vật phẩm Thường (60),
    /// 1 vật phẩm Hiếm (120), 1 phước lành ngẫu nhiên của lớp đang chơi (150). Mỗi món mua 1 lần.
    /// Làm mới (25, tăng 25 mỗi lần) đổi 4 món trừ quả máu. Bảng giữ mở để mua nhiều món liên tiếp.
    /// </summary>
    public sealed class ShopKeeper : PlayerInteractable, IRoomContent
    {
        public const int PotionPrice = 40, CommonPrice = 60, RarePrice = 120, BoonPrice = 150, RerollBase = 25, RerollStep = 25;

        private enum SlotKind { Potion, Item, Boon }

        private sealed class Slot
        {
            public SlotKind Kind;
            public ItemDefinition Item;
            public int Price;
            public bool Sold;
        }

        [SerializeField] private float _potionHealPercent = 0.4f;

        private readonly List<Slot> _slots = new();
        private SeededRandom _rng;
        private int _rerolls;
        private GameObject _customer;

        public int RerollPrice => RerollBase + RerollStep * _rerolls;
        public int SlotCount => _slots.Count;

        protected override string Prompt => "Bấm E để mua đồ";

        public void SetupContent(RoomInstance room, int lootSeed) => Stock(lootSeed);

        private void Start()
        {
            if (_rng == null) Stock(SeedHash.Combine(1234, Mathf.RoundToInt(transform.position.x * 31f + transform.position.z)));
        }

        public void Stock(int seed)
        {
            _rng = new SeededRandom(seed);
            _rerolls = 0;
            _slots.Clear();
            _slots.Add(new Slot { Kind = SlotKind.Potion, Price = PotionPrice });
            for (int i = 0; i < 4; i++) _slots.Add(new Slot());
            RollGoods();
        }

        private void RollGoods()
        {
            GameDatabase db = GameDatabase.Instance;
            var taken = new HashSet<ItemDefinition>();
            ItemDefinition Pick(ItemRarity rarity)
            {
                var c = new List<ItemDefinition>();
                if (db != null) foreach (ItemDefinition it in Meta.MetaProgress.AvailableItems(db.Items)) if (it.Rarity == rarity && !taken.Contains(it) && it.MaxStacks > 1) c.Add(it);
                if (c.Count == 0) return null;
                ItemDefinition p = _rng.Pick(c);
                taken.Add(p);
                return p;
            }
            _slots[1] = new Slot { Kind = SlotKind.Item, Item = Pick(ItemRarity.Common), Price = CommonPrice };
            _slots[2] = new Slot { Kind = SlotKind.Item, Item = Pick(ItemRarity.Common), Price = CommonPrice };
            _slots[3] = new Slot { Kind = SlotKind.Item, Item = Pick(ItemRarity.Rare), Price = RarePrice };
            _slots[4] = new Slot { Kind = SlotKind.Boon, Price = BoonPrice };
        }

        protected override void OnInteract(GameObject player)
        {
            _customer = player;
            Publish();
        }

        private void Publish()
        {
            if (_customer == null) return;
            int gold = _customer.TryGetComponent(out Wallet w) ? w.Gold : 0;
            bool boonAvailable = AvailableBoons().Count > 0;
            var options = new ChoiceOption[_slots.Count + 1];
            for (int i = 0; i < _slots.Count; i++)
            {
                Slot s = _slots[i];
                bool can = !s.Sold && gold >= s.Price && (s.Kind != SlotKind.Boon || boonAvailable) && (s.Kind != SlotKind.Item || s.Item != null);
                string price = s.Sold ? "ĐÃ BÁN" : $"{s.Price} Hạt Vàng";
                options[i] = s.Kind switch
                {
                    SlotKind.Potion => new ChoiceOption("Quả máu lớn", price, $"Hồi {_potionHealPercent * 100f:0}% máu ngay.", new Color(1f, 0.4f, 0.45f), can),
                    SlotKind.Boon => new ChoiceOption("Phước lành ngẫu nhiên", price, boonAvailable ? "Một phước lành của lớp đang chơi (hoặc nâng lên cấp 2)." : "Đã có đủ phước lành.", RewardRoller.BoonColor, can),
                    _ => s.Item != null
                        ? new ChoiceOption(s.Item.DisplayName, $"{RewardRoller.RarityName(s.Item.Rarity)} · {price}", s.Item.Description, RewardRoller.RarityColor(s.Item.Rarity), can)
                        : new ChoiceOption("—", price, "", Color.gray, false),
                };
            }
            options[_slots.Count] = new ChoiceOption("Làm mới hàng", $"{RerollPrice} Hạt Vàng", "Đổi các món (trừ quả máu). Giá tăng 25 mỗi lần.",
                new Color(0.8f, 0.8f, 0.6f), gold >= RerollPrice);
            EventBus.Publish(new ChoiceRequested(this, $"Cửa hàng · bạn có {gold} Hạt Vàng", options, OnChosen, cancellable: true, keepOpen: true,
                onClosed: () => _customer = null));
        }

        /// <summary>Mua ô <paramref name="index"/> (ô cuối = làm mới). Trả về true nếu thành công.</summary>
        public bool Buy(GameObject player, int index)
        {
            if (player == null || !player.TryGetComponent(out Wallet wallet)) return false;
            if (index == _slots.Count)
            {
                if (!wallet.TrySpend(RerollPrice)) return false;
                _rerolls++;
                RollGoods();
                return true;
            }
            if (index < 0 || index >= _slots.Count) return false;
            Slot s = _slots[index];
            if (s.Sold || wallet.Gold < s.Price) return false;

            switch (s.Kind)
            {
                case SlotKind.Potion:
                    if (!player.TryGetComponent(out Health h)) return false;
                    wallet.TrySpend(s.Price);
                    h.Heal(Mathf.Max(1, Mathf.RoundToInt(h.Max * _potionHealPercent)));
                    EventBus.Publish(new Player.PotionUsed(h));
                    break;
                case SlotKind.Item:
                    if (s.Item == null || !player.TryGetComponent(out Inventory inv) || !inv.CanAdd(s.Item)) return false;
                    wallet.TrySpend(s.Price);
                    inv.Add(s.Item);
                    break;
                case SlotKind.Boon:
                    List<BoonDefinition> boons = AvailableBoons(player);
                    if (boons.Count == 0 || !player.TryGetComponent(out BoonCollection col)) return false;
                    wallet.TrySpend(s.Price);
                    col.Add(_rng.Pick(boons));
                    break;
            }
            s.Sold = true;
            return true;
        }

        private void OnChosen(int index)
        {
            Buy(_customer, index);
            Publish(); // cập nhật giá/ô đã bán, bảng vẫn mở
        }

        private List<BoonDefinition> AvailableBoons(GameObject player = null)
        {
            player ??= _customer;
            GameDatabase db = GameDatabase.Instance;
            if (player == null || db == null || !player.TryGetComponent(out BoonCollection col)) return new List<BoonDefinition>();
            ClassDefinition cls = player.TryGetComponent(out PlayerClass pc) ? pc.Current : null;
            return RewardRoller.AvailableBoons(db.Boons, cls, col.LevelOf);
        }

        public bool IsSold(int index) => index >= 0 && index < _slots.Count && _slots[index].Sold;
        public int PriceOf(int index) => index >= 0 && index < _slots.Count ? _slots[index].Price : RerollPrice;
        public ItemDefinition ItemAt(int index) => index >= 0 && index < _slots.Count ? _slots[index].Item : null;
    }
}
