using Lucene.Codecs;
using Lucene.Tests.Index;

namespace Lucene.Tests.Codecs.Asserting;

public class TestAssertingTermVectorsFormat : BaseTermVectorsFormatTestCase
{
    private readonly Codec codec = new AssertingCodec();
    protected override Type GetReadPastLastPositionExceptionClass()
    {
        return typeof(InvalidOperationException);
    }

    protected override Codec GetCodec()
    {
        return codec;
    }
}
