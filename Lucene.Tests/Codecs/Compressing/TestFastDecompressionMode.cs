namespace Lucene.Codecs.Compressing;

public class TestFastDecompressionMode : AbstractTestCompressionMode
{
    public TestFastDecompressionMode()
    {
        base.SetUp();
        mode = CompressionMode.FAST_DECOMPRESSION;
    }
}
