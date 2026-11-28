using UnityEngine;

namespace MushroomHollow.Data
{
    /// <summary>
    /// Lớp gốc cho mọi dữ liệu thiết kế (ClassDefinition, EnemyDefinition, ItemDefinition...).
    /// Mỗi định nghĩa có một <see cref="Id"/> dạng chuỗi cố định (ví dụ "item.second_heart");
    /// file lưu và mạng chỉ lưu id này, không lưu tham chiếu asset (TDD mục 8).
    /// </summary>
    public abstract class DefinitionBase : ScriptableObject
    {
        [Tooltip("Id cố định, dạng <loại>.<tên>, ví dụ item.second_heart. Không đổi sau khi đã phát hành.")]
        [SerializeField] private string _id;

        public string Id => _id;

        /// <summary>Chỉ dùng cho định nghĩa tạo lúc chạy (cấu hình mặc định, test).</summary>
        protected void SetIdForRuntimeInstance(string id) => _id = id;

#if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(_id))
            {
                Debug.LogWarning($"[{GetType().Name}] '{name}' chưa có Id.", this);
            }
        }
#endif
    }
}
