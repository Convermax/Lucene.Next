using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90FieldInfosFormat : BaseFieldInfoFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }

    protected override bool SupportDocValuesSkipIndex()
    {
        return false;
    }
}
