namespace Lucene.Codecs.Lucene90;

public class TestLucene90StoredFieldsFormatMergeInstance : TestLucene90StoredFieldsFormat
{
    protected override bool ShouldTestMergeInstance()
    {
        return true;
    }
}
