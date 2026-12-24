namespace Lucene.Codecs.Lucene90;

public class TestLucene90NormsFormatMergeInstance : TestLucene90NormsFormat
{
    protected override bool ShouldTestMergeInstance()
    {
        return true;
    }
}
