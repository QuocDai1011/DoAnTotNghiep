using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Stats;
using UnityEngine;

namespace MushroomHollow.Gameplay.Meta
{
    /// <summary>
    /// Áp nâng cấp vĩnh viễn của Thợ Rèn lên nhân vật (GDD mục 7): +5% sát thương / cấp, +10 máu tối đa / cấp
    /// (cộng vào <see cref="PlayerStats"/> như một nguồn chỉ số), +1 lượt lướt né (thêm charge cho kỹ năng Space).
    /// Tự áp lại mỗi khi đổi lớp. Nâng cấp ở làng có hiệu lực ngay khi mua (gọi <see cref="Refresh"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MetaPlayerBonuses : MonoBehaviour
    {
        private PlayerStats _stats;
        private PlayerClass _class;
        private AbilityRunner _runner;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _class = GetComponent<PlayerClass>();
            _runner = GetComponent<AbilityRunner>();
        }

        private void OnEnable()
        {
            if (_stats != null) _stats.CollectBonuses += Collect;
            if (_class != null) _class.ClassChanged += OnClassChanged;
            MetaProgress.Changed += Refresh;
        }

        private void OnDisable()
        {
            if (_stats != null) _stats.CollectBonuses -= Collect;
            if (_class != null) _class.ClassChanged -= OnClassChanged;
            MetaProgress.Changed -= Refresh;
        }

        public static void Contribute(StatSheet sheet)
        {
            sheet.Add(StatType.DamagePercent, UpgradeCatalog.DamagePerLevel * MetaProgress.Level(UpgradeCatalog.Damage));
            sheet.Add(StatType.MaxHealthFlat, UpgradeCatalog.HealthPerLevel * MetaProgress.Level(UpgradeCatalog.Health));
        }

        private void Collect(StatSheet sheet) => Contribute(sheet);

        private void OnClassChanged(PlayerClass pc) => ApplyDash();

        /// <summary>Tính lại chỉ số + lượt lướt sau khi mua nâng cấp.</summary>
        public void Refresh()
        {
            if (this == null || !isActiveAndEnabled) return;
            _stats?.Recompute();
            ApplyDash();
        }

        private void ApplyDash()
        {
            if (_runner == null || _class == null || _class.Current == null || _class.Current.Dash == null) return;
            int charges = _class.Current.Dash.Charges + MetaProgress.Level(UpgradeCatalog.Dash);
            if (_runner.CooldownOf(AbilitySlot.Dash)?.MaxCharges != charges) _runner.SetMaxCharges(AbilitySlot.Dash, charges);
        }
    }
}
