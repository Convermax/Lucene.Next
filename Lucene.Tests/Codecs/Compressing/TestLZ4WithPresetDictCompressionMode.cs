using Lucene.Codecs.Lucene90;

namespace Lucene.Codecs.Compressing;

public class TestLZ4WithPresetDictCompressionMode : AbstractTestCompressionMode
{
    public TestLZ4WithPresetDictCompressionMode()
    {
        base.SetUp();
        mode = new LZ4WithPresetDictCompressionMode();
    }
}
