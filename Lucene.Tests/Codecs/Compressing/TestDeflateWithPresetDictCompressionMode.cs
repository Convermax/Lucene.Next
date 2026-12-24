using Lucene.Codecs.Lucene90;

namespace Lucene.Codecs.Compressing;

public class TestDeflateWithPresetDictCompressionMode : AbstractTestCompressionMode
{
    public TestDeflateWithPresetDictCompressionMode()
    {
        base.SetUp();
        mode = new DeflateWithPresetDictCompressionMode();
    }
}
