using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using UnityEngine;

namespace MushroomHollow.Gameplay.Enemies
{
    /// <summary>Vụ nổ chậm của tinh anh Nổ Tung: vòng đỏ lớn dần rồi nổ, trúng người chơi. Tự hủy sau khi nổ.</summary>
    public sealed class DelayedBlast : MonoBehaviour
    {
        private float _delay, _radius, _damage, _t;
        private GroundTelegraph _telegraph;

        public void Begin(float delay, float radius, float damage)
        {
            _delay = delay;
            _radius = radius;
            _damage = damage;
            GameDatabase db = GameDatabase.Instance;
            if (db != null && db.TelegraphCircle != null) _telegraph = GroundTelegraph.Spawn(db.TelegraphCircle, transform.position, radius);
        }

        private void Update()
        {
            _t += Time.deltaTime;
            if (_telegraph != null) _telegraph.Show(transform.position, _radius, _t / _delay);
            if (_t < _delay) return;
            if (_telegraph != null) _telegraph.Hide();
            CameraShake.Shake(0.4f);
            DamageInfo info = DamageInfo.Simple(_damage, Team.Enemy, null);
            info.Knockback = 8f;
            AreaDamage.Apply(transform.position, _radius, info, PhysicsLayers.PlayerHurtboxMask);
            Destroy(gameObject);
        }
    }
}
