using Lucene.Codecs;
using Lucene.Tests.Index;

namespace Lucene.Tests.Codecs.Asserting;

public class TestAssertingPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = new AssertingCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }

    protected override bool IsPostingsEnumReuseImplemented()
    {
        return false;
    }
}
