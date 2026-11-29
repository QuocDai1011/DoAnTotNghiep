using System;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Abilities.Swordsman;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Stats
{
    /// <summary>
    /// Đẩy <see cref="StatSheet"/> (lớp + vật phẩm) sang các component thật: máu tối đa, giáp, tốc chạy,
    /// chí mạng, % sát thương, giảm hồi chiêu. Gọi <see cref="Recompute"/> mỗi khi đổi lớp hoặc nhặt vật phẩm.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerStats : MonoBehaviour
    {
        private Health _health;
        private PlayerController _controller;
        private CombatStats _combat;
        private AbilityRunner _runner;
        private RootedBodyPassive _rooted;
        private PlayerEnergy _energy;

        public StatSheet Sheet { get; } = new();

        /// <summary>Bộ cộng chỉ số từ vật phẩm (Inventory đăng ký).</summary>
        public event Action<StatSheet> CollectBonuses;
        public event Action<PlayerStats> Recomputed;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<CombatStats>();
            _runner = GetComponent<AbilityRunner>();
            _rooted = GetComponent<RootedBodyPassive>();
            _energy = GetComponent<PlayerEnergy>();
            Sheet.BaseMaxHealth = _health.Max;
            Sheet.BaseCritMultiplier = _combat != null ? _combat.CritMultiplier : 1.5f;
            Sheet.BaseArmor = _health.Armor;
            Sheet.BaseMoveSpeed = _controller.MoveSpeed;
            Sheet.BaseCritChance = _combat != null ? _combat.CritChance : 0.05f;
        }

        public void SetBase(int maxHealth, float armor, float moveSpeed, float critChance)
        {
            Sheet.BaseMaxHealth = maxHealth;
            Sheet.BaseArmor = armor;
            Sheet.BaseMoveSpeed = moveSpeed;
            Sheet.BaseCritChance = critChance;
        }

        /// <param name="refillHealth">Đổi lớp: đầy máu. Nhặt vật phẩm: chỉ cộng phần máu tối đa tăng thêm.</param>
        public void Recompute(bool refillHealth = false)
        {
            int oldMax = _health.Max;
            Sheet.ClearBonuses();
            CollectBonuses?.Invoke(Sheet);

            int newMax = Sheet.MaxHealth;
            _health.SetMaxHealth(newMax, refillHealth);
            if (!refillHealth && newMax > oldMax && !_health.IsDead) _health.Heal(newMax - oldMax);

            _health.Armor = Sheet.Armor;
            if (_rooted != null) _rooted.BaseArmor = Sheet.Armor;
            _controller.MoveSpeed = Sheet.MoveSpeed;
            if (_combat != null)
            {
                _combat.CritChance = Sheet.CritChance;
                _combat.CritMultiplier = Sheet.CritMultiplier;
                _combat.DamageBonus = Sheet.Bonus(StatType.DamagePercent);
                _combat.PrimaryDamageBonus = Sheet.Bonus(StatType.PrimaryDamagePercent);
            }
            if (_runner != null) _runner.CooldownMultiplier = Sheet.CooldownMultiplier;
            if (_energy != null) _energy.GainMultiplier = Sheet.EnergyGainMultiplier;
            Recomputed?.Invoke(this);
        }
    }
}
