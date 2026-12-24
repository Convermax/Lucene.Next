using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90NormsFormat : BaseNormsFormatTestCase
{
    private readonly Codec codec = TestUtil.GetDefaultCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
