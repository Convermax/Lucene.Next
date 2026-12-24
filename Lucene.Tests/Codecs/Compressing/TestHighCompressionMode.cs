namespace Lucene.Codecs.Compressing;

public class TestHighCompressionMode : AbstractTestCompressionMode
{
    public TestHighCompressionMode()
    {
        base.SetUp();
        mode = CompressionMode.HIGH_COMPRESSION;
    }
}
