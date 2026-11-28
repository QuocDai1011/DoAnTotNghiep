using System.Collections.Generic;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Player;
using UnityEngine;

namespace MushroomHollow.Gameplay.Hazards
{
    /// <summary>
    /// Sàn trơn (mối nguy Tầng 2): vùng hình hộp trên sàn; người chơi đứng trong vùng thì tăng/giảm tốc chậm hẳn
    /// (<see cref="_accelerationTime"/> thay vì 0,08 s) nên trượt theo quán tính. Quái bay/bò không bị ảnh hưởng.
    /// Không dùng trigger vật lý: duyệt danh sách người chơi (ít) và so trong tọa độ cục bộ.
    /// </summary>
    public sealed class SlipperyZone : MonoBehaviour
    {
        [Tooltip("Kích thước vùng (m), tâm ở gốc object, mặt sàn ở y = 0.")]
        [SerializeField] private Vector2 _size = new(4f, 4f);
        [SerializeField, Min(0.08f)] private float _accelerationTime = 0.65f;

        public Vector2 Size => _size;

        private void Update()
        {
            IReadOnlyList<Health> players = CombatRegistry.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Health p = players[i];
                if (p == null || p.IsDead || !Contains(p.transform.position)) continue;
                if (p.TryGetComponent(out PlayerController pc)) pc.SetSlippery(_accelerationTime);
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
            Gizmos.color = new Color(0.6f, 0.9f, 1f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * 0.05f, new Vector3(_size.x, 0.1f, _size.y));
        }
#endif
    }
}
