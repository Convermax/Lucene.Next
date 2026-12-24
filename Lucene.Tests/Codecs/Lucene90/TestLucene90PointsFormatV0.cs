using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Index;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90PointsFormatV0 : BasePointsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new AnonymousAssertingCodec();
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override PointsFormat PointsFormat()
        {
            return new Lucene90PointsFormat(Lucene90PointsFormat.VERSION_START);
        }
    }
}
