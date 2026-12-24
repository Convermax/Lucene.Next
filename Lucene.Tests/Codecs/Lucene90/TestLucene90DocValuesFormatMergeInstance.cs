namespace Lucene.Codecs.Lucene90;

public class TestLucene90DocValuesFormatMergeInstance : TestLucene90DocValuesFormat
{
    protected override bool ShouldTestMergeInstance()
    {
        return true;
    }
}
