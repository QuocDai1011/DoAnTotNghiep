namespace MushroomHollow.Core
{
    /// <summary>
    /// Component muốn được báo khi lấy ra / trả về pool (reset máu, xóa vệt đạn...).
    /// Mọi component cài interface này trên prefab (kể cả con) đều được gọi.
    /// </summary>
    public interface IPoolable
    {
        /// <summary>Gọi sau khi đã đặt vị trí và bật GameObject.</summary>
        void OnSpawned();

        /// <summary>Gọi trước khi tắt GameObject và trả về pool.</summary>
        void OnDespawned();
    }
}
