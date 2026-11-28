using UnityEngine;

namespace MushroomHollow.Data
{
    /// <summary>
    /// Phòng mẫu (GDD mục 6, TDD mục 6 bước 4): một prefab thiết kế sẵn + dữ liệu để bộ ghép phòng chọn.
    /// Mọi phòng mẫu đều có đủ 4 cửa (Bắc, Đông, Nam, Tây); cửa không dùng được xây tường chắn khi ghép,
    /// nên mẫu nào cũng hợp với mọi mặt nạ cửa.
    /// </summary>
    [CreateAssetMenu(menuName = "Mushroom Hollow/Room Template", fileName = "RMT_New")]
    public sealed class RoomTemplate : DefinitionBase
    {
        [SerializeField] private RoomType _type = RoomType.Combat;
        [Tooltip("Prefab có component RoomInstance (NavMesh nướng sẵn bên trong).")]
        [SerializeField] private GameObject _prefab;
        [Tooltip("Cạnh sàn phòng (m). GDD: nhỏ 12, lớn 20, tối đa 24.")]
        [SerializeField, Range(8f, 24f)] private float _size = 12f;
        [Tooltip("Tỉ lệ được chọn so với các mẫu cùng loại.")]
        [SerializeField, Min(0f)] private float _weight = 1f;

        [Header("Đợt quái (chỉ phòng có quái)")]
        [SerializeField, Min(0)] private int _wavesMin = 1;
        [SerializeField, Min(0)] private int _wavesMax = 2;
        [Tooltip("Nhân với ngân sách độ khó của tầng (Tinh anh, Boss mạnh hơn).")]
        [SerializeField, Min(0f)] private float _budgetMultiplier = 1f;

        public RoomType Type => _type;
        public GameObject Prefab => _prefab;
        public float Size => _size;
        public float Weight => _weight;
        public int WavesMin => _wavesMin;
        public int WavesMax => Mathf.Max(_wavesMin, _wavesMax);
        public float BudgetMultiplier => _budgetMultiplier;
        public bool HasEnemies => _wavesMax > 0;
    }
}
