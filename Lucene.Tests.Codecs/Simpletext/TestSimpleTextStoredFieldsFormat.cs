using Lucene.Tests.Index;

namespace Lucene.Codecs.Simpletext;

public class TestSimpleTextStoredFieldsFormat : BaseStoredFieldsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }
}
