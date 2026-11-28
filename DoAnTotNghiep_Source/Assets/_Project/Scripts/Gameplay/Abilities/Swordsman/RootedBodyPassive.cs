using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Abilities.Swordsman
{
    /// <summary>
    /// Nội tại "Thân Rễ" của Kiếm Sĩ: đứng yên 1 s thì tăng 20% giáp (cộng thẳng: 15% → 35%, tối đa 75%),
    /// di chuyển lại thì mất ngay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RootedBodyPassive : MonoBehaviour
    {
        [SerializeField] private float _delay = 1f;
        [SerializeField] private float _armorBonus = 0.2f;
        [SerializeField] private float _stillSpeed = 0.15f;

        private PlayerController _controller;
        private Health _health;
        private float _stillTime;

        public float BaseArmor { get; set; }
        public bool Active { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
            BaseArmor = _health.Armor;
        }

        private void Update()
        {
            Vector3 v = _controller.Velocity;
            bool still = new Vector2(v.x, v.z).magnitude < _stillSpeed && !_controller.IsDashing;
            _stillTime = still ? _stillTime + Time.deltaTime : 0f;
            bool active = _stillTime >= _delay;
            if (active == Active) return;
            Active = active;
            _health.Armor = active ? BaseArmor + _armorBonus : BaseArmor;
        }

        private void OnDisable()
        {
            if (_health != null && Active) _health.Armor = BaseArmor;
            Active = false;
            _stillTime = 0f;
        }
    }
}
