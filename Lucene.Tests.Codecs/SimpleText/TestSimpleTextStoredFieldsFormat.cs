using Lucene.Tests.Index;

namespace Lucene.Codecs.SimpleText;

public class TestSimpleTextStoredFieldsFormat : BaseStoredFieldsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }
}
