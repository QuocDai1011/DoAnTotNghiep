using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Network;
using NUnit.Framework;

namespace MushroomHollow.Tests.PlayMode
{
    /// <summary>Mọi test PlayMode dùng tiến trình trong bộ nhớ: không đọc/ghi file lưu thật của người chơi.</summary>
    [SetUpFixture]
    public sealed class MetaTestSetup
    {
        [OneTimeSetUp]
        public void UseMemory()
        {
            MetaProgress.UseStore(new MemoryMetaStore());
            NetSession.AutoSingle = false; // không tạo NetworkRunner chơi đơn trong mọi test; test mạng tự bật khi cần
        }
        // Không trả lại kho thật khi xong: thoát Play Mode có thể tự lưu, không được ghi đè khe lưu của người chơi.
        [OneTimeTearDown] public void Restore() => MetaProgress.UseStore(new MemoryMetaStore());
    }
}
