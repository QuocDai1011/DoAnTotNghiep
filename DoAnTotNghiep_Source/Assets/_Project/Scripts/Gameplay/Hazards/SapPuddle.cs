using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using UnityEngine;

namespace MushroomHollow.Gameplay.Hazards
{
    /// <summary>
    /// Vũng nhựa cây (mối nguy Tầng 3): người chơi đứng trong vùng bị hiệu ứng Chậm <see cref="_slow"/> (làm mới liên tục,
    /// ra khỏi vùng thì hết sau <see cref="_linger"/> s). Hình hộp trên sàn, so trong tọa độ cục bộ như <see cref="SlipperyZone"/>.
    /// </summary>
    public sealed class SapPuddle : MonoBehaviour
    {
        [SerializeField] private Vector2 _size = new(4f, 4f);
        [SerializeField, Range(0f, 0.9f)] private float _slow = 0.4f;
        [SerializeField, Min(0.05f)] private float _linger = 0.3f;

        public Vector2 Size => _size;
        public float Slow => _slow;

        private void Update()
        {
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead || !Contains(p.transform.position)) continue;
                if (p.TryGetComponent(out StatusEffectHandler status)) status.Apply(StatusType.Slow, _linger, gameObject, _slow);
            }
        }

        public bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            return Mathf.Abs(local.x) <= _size.x * 0.5f && Mathf.Abs(local.z) <= _size.y * 0.5f && local.y > -0.5f && local.y < 2f;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.5f, 0.15f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * 0.05f, new Vector3(_size.x, 0.1f, _size.y));
        }
#endif
    }
}
