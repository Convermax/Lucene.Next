using Lucene.Codecs;
using Lucene.Tests.Index;

namespace Lucene.Tests.Codecs.Asserting;

public class TestAssertingNormsFormat : BaseNormsFormatTestCase
{
    private readonly Codec codec = new AssertingCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
