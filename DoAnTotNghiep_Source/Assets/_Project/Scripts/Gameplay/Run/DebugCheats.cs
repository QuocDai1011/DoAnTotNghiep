using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomHollow.Gameplay.Run
{
    /// <summary>
    /// Phím debug (T10) – chỉ có trong Editor và Development Build, bản build playtest không có:
    /// (F1 bảng debug nằm ở AbilityDebugHud, dùng được ở mọi scene) · F2 bất tử · F3 +100 Hạt Vàng · F4 nhảy tới phòng kế tiếp · F5 nhảy tới phòng Boss ·
    /// F6 hạ mọi quái đang sống · F7 đầy năng lượng · F8 xuống tầng kế tiếp (T12).
    /// </summary>
    public sealed class DebugCheats : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private FloorManager _floor;

        private int _roomCursor;
        private bool _god;

        public bool GodMode => _god;

        private void Awake()
        {
            if (_floor == null) _floor = GetComponent<FloorManager>();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f2Key.wasPressedThisFrame) ToggleGod();
            if (kb.f3Key.wasPressedThisFrame) AddGold(100);
            if (kb.f4Key.wasPressedThisFrame) JumpToNextRoom();
            if (kb.f5Key.wasPressedThisFrame) JumpToBoss();
            if (kb.f6Key.wasPressedThisFrame) KillAllEnemies();
            if (kb.f7Key.wasPressedThisFrame) FillEnergy();
            if (kb.f8Key.wasPressedThisFrame) NextFloor();
        }

        private static Health Player => CombatRegistry.Players.Count > 0 ? CombatRegistry.Players[0] : null;

        public void ToggleGod()
        {
            Health p = Player;
            if (p == null || !p.TryGetComponent(out Invulnerability inv)) return;
            _god = !_god;
            if (_god) inv.PushLock(); else inv.PopLock();
            EventBus.Publish(new FloatingText(_god ? "BẤT TỬ" : "Hết bất tử", p.transform.position, Color.yellow));
        }

        public void AddGold(int amount)
        {
            Health p = Player;
            if (p != null && p.TryGetComponent(out Wallet w)) w.AddGold(amount);
        }

        public void JumpToNextRoom()
        {
            if (_floor == null || _floor.Rooms.Count == 0) return;
            _roomCursor = (_roomCursor + 1) % _floor.Rooms.Count;
            Teleport(_floor.Rooms[_roomCursor]);
        }

        public void JumpToBoss()
        {
            if (_floor == null || _floor.Graph == null) return;
            Teleport(_floor.RoomOf(_floor.Graph.Boss));
        }

        private static void Teleport(RoomInstance room)
        {
            Health p = Player;
            if (room == null || p == null || !p.TryGetComponent(out PlayerController pc)) return;
            room.gameObject.SetActive(true);
            pc.Teleport(room.transform.position + new Vector3(0f, 0.05f, -room.Size * 0.3f));
        }

        public static void KillAllEnemies()
        {
            var list = new List<Health>(CombatRegistry.Enemies);
            foreach (Health e in list)
                if (e != null && !e.IsDead) e.ApplyDamage(DamageInfo.Simple(999999f, Team.Player, Player != null ? Player.gameObject : null));
        }

        /// <summary>Sang tầng kế tiếp như khi bước qua cổng sau boss (tầng cuối: thắng run).</summary>
        public static void NextFloor() => EventBus.Publish(new FloorExitRequested());

        public static void FillEnergy()
        {
            Health p = Player;
            if (p != null && p.TryGetComponent(out PlayerEnergy e)) e.Add(e.Max);
        }
#endif
    }
}
