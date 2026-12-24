using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90LiveDocsFormat : BaseLiveDocsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }
}
