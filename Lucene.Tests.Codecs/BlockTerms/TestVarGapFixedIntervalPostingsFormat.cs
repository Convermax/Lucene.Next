using Lucene.Tests.Codecs.BlockTerms;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.BlockTerms;

public class TestVarGapFixedIntervalPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new LuceneVarGapDocFreqInterval(TestUtil.NextInt(Random(), 1, 100), TestUtil.NextInt(Random(), 1, 1000)));
    protected override Codec GetCodec()
    {
        return codec;
    }
}
