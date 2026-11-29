using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Rewards
{
    /// <summary>Người chơi mở quả cầu thưởng: UI hiện bảng 3 thẻ (tầng UI nghe sự kiện này, Gameplay không biết UI).</summary>
    public readonly struct RewardOpened : IEvent
    {
        public readonly RewardOrb Orb;
        public readonly GameObject Player;
        public RewardOpened(RewardOrb orb, GameObject player) { Orb = orb; Player = player; }
    }

    /// <summary>Đã chọn xong (hoặc quả cầu biến mất): UI đóng bảng.</summary>
    public readonly struct RewardClosed : IEvent
    {
        public readonly RewardOrb Orb;
        public RewardClosed(RewardOrb orb) => Orb = orb;
    }

    /// <summary>
    /// Quả cầu thưởng xuất hiện giữa phòng khi dọn sạch (vàng = vật phẩm, tím = phước lành).
    /// Đứng gần, bấm Tương tác (E / X) → bảng 3 thẻ; chọn 1 thẻ → nhận, quả cầu biến mất.
    /// Đóng bảng mà chưa chọn thì quả cầu vẫn còn, quay lại chọn sau được.
    /// </summary>
    public sealed class RewardOrb : MonoBehaviour, IPoolable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private float _radius = 1.8f;
        [SerializeField] private Renderer _renderer;
        [SerializeField] private Light _light;
        [SerializeField] private Transform _spin;

        private readonly List<RewardOffer> _offers = new(3);
        private readonly Dictionary<Health, PlayerController> _controllers = new();
        private MaterialPropertyBlock _block;
        private bool _open;

        public IReadOnlyList<RewardOffer> Offers => _offers;
        public RewardKind Kind { get; private set; }
        public bool IsOpen => _open;
        public bool Taken { get; private set; }

        public void Setup(RewardKind kind, List<RewardOffer> offers)
        {
            Kind = kind;
            _offers.Clear();
            _offers.AddRange(offers);
            Taken = false;
            _open = false;
            Color c = kind == RewardKind.Boon ? RewardRoller.BoonColor : new Color(1f, 0.82f, 0.25f);
            _block ??= new MaterialPropertyBlock();
            if (_renderer != null)
            {
                _block.SetColor(BaseColorId, c);
                _block.SetColor(EmissionId, c * 2f);
                _renderer.SetPropertyBlock(_block);
            }
            if (_light != null) _light.color = c;
        }

        private void Update()
        {
            if (_spin != null)
            {
                _spin.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
                _spin.localPosition = Vector3.up * (1f + Mathf.Sin(Time.time * 2.5f) * 0.12f);
            }
            if (_open || Taken) return;

            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsProxy || p.IsDead || !InRange(p.transform.position)) continue;
                Interaction.InteractPrompt.Request(Kind == RewardKind.Boon ? "Bấm E để chọn phước lành" : "Bấm E để chọn vật phẩm", 5);
                if (!_controllers.TryGetValue(p, out PlayerController pc)) _controllers[p] = pc = p.GetComponent<PlayerController>();
                if (pc != null && pc.CurrentInput.IsPressed(PlayerButtons.Interact)) { Open(p.gameObject); return; }
            }
        }

        public bool InRange(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= _radius * _radius;
        }

        public void Open(GameObject player)
        {
            if (_open || Taken || _offers.Count == 0) return;
            _open = true;
            EventBus.Publish(new RewardOpened(this, player));
        }

        /// <summary>Đóng bảng mà không chọn (quả cầu còn lại).</summary>
        public void Close()
        {
            if (!_open) return;
            _open = false;
            EventBus.Publish(new RewardClosed(this));
        }

        /// <summary>Chọn thẻ <paramref name="index"/> cho người chơi <paramref name="player"/>.</summary>
        public bool Choose(int index, GameObject player)
        {
            if (Taken || player == null || index < 0 || index >= _offers.Count) return false;
            RewardOffer o = _offers[index];
            bool ok = o.Kind == RewardKind.Item
                ? player.TryGetComponent(out Inventory inv) && inv.Add(o.Item)
                : player.TryGetComponent(out BoonCollection boons) && boons.Add(o.Boon) > 0;
            if (!ok) return false;
            Taken = true;
            _open = false;
            EventBus.Publish(new RewardClosed(this));
            PoolService.Release(gameObject);
            return true;
        }


        void IPoolable.OnSpawned() { Taken = false; _open = false; }

        void IPoolable.OnDespawned()
        {
            if (_open) EventBus.Publish(new RewardClosed(this));
            _open = false;
        }
    }
}
