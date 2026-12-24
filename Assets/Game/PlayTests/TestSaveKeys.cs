#if UNITY_EDITOR
using NUnit.Framework;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>개발자가 저장해 둔 판을 건드리지 않도록 모든 재생 테스트는 시험용 이름으로 저장한다.</summary>
    [SetUpFixture]
    public class TestSaveKeys
    {
        [OneTimeSetUp]
        public void Use()
        {
            SaveSlot.UseKeys("test.play.");
            SaveSlot.Clear();
        }

        [OneTimeTearDown]
        public void Restore()
        {
            SaveSlot.Clear();
            SaveSlot.UseKeys(SaveSlot.DefaultKeys);
        }
    }
}
#endif
