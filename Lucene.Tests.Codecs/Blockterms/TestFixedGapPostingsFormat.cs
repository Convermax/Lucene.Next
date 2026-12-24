using Lucene.Tests.Codecs.Blockterms;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Blockterms;

public class TestFixedGapPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new LuceneFixedGap(TestUtil.NextInt(Random(), 1, 1000)));
    protected override Codec GetCodec()
    {
        return codec;
    }
}
