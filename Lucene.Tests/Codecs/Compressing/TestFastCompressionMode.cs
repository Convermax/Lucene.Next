namespace Lucene.Codecs.Compressing;

public class TestFastCompressionMode : AbstractTestCompressionMode
{
    public TestFastCompressionMode()
    {
        base.SetUp();
        mode = CompressionMode.Fast;
    }
}
