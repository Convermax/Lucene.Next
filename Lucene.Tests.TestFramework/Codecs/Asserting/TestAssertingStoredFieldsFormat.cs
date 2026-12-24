using Lucene.Codecs;
using Lucene.Tests.Index;

namespace Lucene.Tests.Codecs.Asserting;

public class TestAssertingStoredFieldsFormat : BaseStoredFieldsFormatTestCase
{
    private readonly Codec codec = new AssertingCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
