using MushroomHollow.Gameplay.Meta;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>Mọi test trong namespace dùng tiến trình trong bộ nhớ: không đọc/ghi file lưu thật của người chơi.</summary>
    [SetUpFixture]
    public sealed class MetaTestSetup
    {
        [OneTimeSetUp] public void UseMemory() => MetaProgress.UseStore(new MemoryMetaStore());
        // Không trả lại kho thật khi xong: thoát Play Mode có thể tự lưu, không được ghi đè khe lưu của người chơi.
        [OneTimeTearDown] public void Restore() => MetaProgress.UseStore(new MemoryMetaStore());
    }
}
