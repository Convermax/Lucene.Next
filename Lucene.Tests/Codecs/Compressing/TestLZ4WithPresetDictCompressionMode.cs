using Lucene.Codecs.Lucene90;

namespace Lucene.Codecs.Compressing;

public class TestLZ4WithPresetDictCompressionMode : AbstractTestCompressionMode
{
    public TestLZ4WithPresetDictCompressionMode()
    {
        base.SetUp();
        mode = new LZ4WithPresetDictCompressionMode();
    }

    public virtual void TestCorruptHeader()
    {
        int originalLength = 100;
        AssertCorruptHeader(originalLength, -1, 10);
        AssertCorruptHeader(originalLength, originalLength + 1, 10);
        AssertCorruptHeader(originalLength, int.MaxValue - 64, 10);
        AssertCorruptHeader(originalLength, 10, 0);
        AssertCorruptHeader(originalLength, 10, -1);
        AssertCorruptHeader(originalLength, 10, originalLength + 1);
    }
}
