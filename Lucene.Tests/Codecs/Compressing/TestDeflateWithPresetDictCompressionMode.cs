using Lucene.Codecs.Lucene90;

namespace Lucene.Codecs.Compressing;

public class TestDeflateWithPresetDictCompressionMode : AbstractTestCompressionMode
{
    public TestDeflateWithPresetDictCompressionMode()
    {
        base.SetUp();
        mode = new DeflateWithPresetDictCompressionMode();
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
