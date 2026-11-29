using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Dungeon
{
    /// <summary>Người chơi kích hoạt cổng xuống tầng.</summary>
    public readonly struct FloorExitRequested : IEvent { }

    /// <summary>
    /// Cổng xuống tầng ở phòng Boss: hiện ra khi phòng được dọn sạch; người chơi đứng gần và bấm Tương tác (E / X).
    /// FloorManager nghe <see cref="FloorExitRequested"/> để sinh tầng tiếp theo.
    /// </summary>
    public sealed class ExitPortal : MonoBehaviour
    {
        [SerializeField] private float _radius = 1.8f;
        [SerializeField] private Transform _visual;
        [SerializeField] private float _spin = 60f;

        private readonly Dictionary<Health, PlayerController> _controllers = new();
        private bool _used;

        private void OnEnable() => _used = false;

        private void Update()
        {
            if (_visual != null) _visual.Rotate(0f, _spin * Time.deltaTime, 0f, Space.World);
            if (_used) return;

            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsProxy || p.IsDead) continue;
                Vector3 d = p.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > _radius * _radius) continue;
                if (Village.PartySession.Active)
                {
                    // Co-op (T18): cả đội cùng đứng ở cổng 2 s, hoặc một người đứng 10 s → Master đưa cả đội xuống tầng.
                    PartyVote.Request(PartyVote.Portal);
                    Interaction.InteractPrompt.Request($"Cổng xuống tầng · cả đội cùng đứng {PartyVote.TeamSeconds:0} s, hoặc một người đứng {PartyVote.SoloSeconds:0} s", 10);
                    return;
                }
                Interaction.InteractPrompt.Request("Bấm E để đi qua cổng", 10);
                if (!_controllers.TryGetValue(p, out PlayerController pc)) _controllers[p] = pc = p.GetComponent<PlayerController>();
                if (pc != null && pc.CurrentInput.IsPressed(PlayerButtons.Interact)) Use();
            }
        }

        public void Use()
        {
            if (_used) return;
            _used = true;
            EventBus.Publish(new FloorExitRequested());
        }

    }
}
