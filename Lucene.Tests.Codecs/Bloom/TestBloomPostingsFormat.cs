using Lucene.Tests.Codecs.Bloom;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Bloom;

public class TestBloomPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new TestBloomFilteredLucenePostings());
    protected override Codec GetCodec()
    {
        return codec;
    }
}
