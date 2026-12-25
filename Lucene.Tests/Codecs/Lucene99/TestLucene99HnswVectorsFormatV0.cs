using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;

namespace Lucene.Codecs.Lucene99;

public class TestLucene99HnswVectorsFormatV0 : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(DefaultMaxConn, DefaultBeamWidth, DefaultNumMergeWorker, null, 0));
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}
