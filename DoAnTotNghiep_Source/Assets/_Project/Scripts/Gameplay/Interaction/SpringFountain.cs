using MushroomHollow.Core;
using MushroomHollow.Data;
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
    /// Suối hồi phục (GDD mục 4): dùng 1 lần – hồi 30% máu, HOẶC đổi lấy 1 phước lành (mở bảng 3 phước lành theo LootSeed).
    /// Dùng xong thì nước tối màu lại.
    /// </summary>
    public sealed class SpringFountain : PlayerInteractable, IRoomContent
    {
        [SerializeField] private float _healPercent = 0.3f;
        [SerializeField] private Renderer _water;
        [SerializeField] private RewardOrb _orbPrefab;

        private int _seed = 4242;
        private bool _used;

        public bool Used => _used;
        protected override string Prompt => "Bấm E để dùng suối";
        protected override bool CanInteract => !_used;

        public void SetupContent(RoomInstance room, int lootSeed)
        {
            _seed = lootSeed;
            _used = false;
        }

        protected override void OnInteract(GameObject player)
        {
            bool boons = AvailableBoons(player) > 0;
            var options = new[]
            {
                new ChoiceOption("Uống nước suối", "Hồi máu", $"Hồi {_healPercent * 100f:0}% máu tối đa.", new Color(0.4f, 0.9f, 0.9f)),
                new ChoiceOption("Dâng nước cho Cây Mẹ", "Phước lành", boons ? "Chọn 1 trong các phước lành của lớp đang chơi." : "Đã có đủ phước lành.", RewardRoller.BoonColor, boons),
            };
            EventBus.Publish(new ChoiceRequested(this, "Suối hồi phục (dùng 1 lần)", options, i => Use(player, i)));
        }

        /// <summary>0 = hồi máu, 1 = phước lành.</summary>
        public bool Use(GameObject player, int option)
        {
            if (_used || player == null) return false;
            if (option == 0)
            {
                if (!player.TryGetComponent(out Health h)) return false;
                h.Heal(Mathf.Max(1, Mathf.RoundToInt(h.Max * _healPercent)));
            }
            else
            {
                GameDatabase db = GameDatabase.Instance;
                if (db == null || _orbPrefab == null || !player.TryGetComponent(out BoonCollection col)) return false;
                ClassDefinition cls = player.TryGetComponent(out PlayerClass pc) ? pc.Current : null;
                var offers = RewardRoller.RollBoons(new SeededRandom(_seed), db.Boons, cls, col.LevelOf);
                if (offers.Count == 0) return false;
                RewardOrb orb = PoolService.Spawn(_orbPrefab, transform.position + transform.forward * 1.6f, Quaternion.identity);
                orb.Setup(RewardKind.Boon, offers);
                orb.Open(player);
            }
            _used = true;
            if (_water != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(0.12f, 0.25f, 0.3f));
                block.SetColor("_EmissionColor", Color.black);
                _water.SetPropertyBlock(block); // nước tối lại: đã dùng
            }
            return true;
        }

        private static int AvailableBoons(GameObject player)
        {
            GameDatabase db = GameDatabase.Instance;
            if (db == null || !player.TryGetComponent(out BoonCollection col)) return 0;
            ClassDefinition cls = player.TryGetComponent(out PlayerClass pc) ? pc.Current : null;
            return RewardRoller.AvailableBoons(db.Boons, cls, col.LevelOf).Count;
        }
    }
}
