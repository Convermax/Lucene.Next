using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene99;

public class TestLucene99SegmentInfoFormat : BaseSegmentInfoFormatTestCase
{
    public TestLucene99SegmentInfoFormat(ITestOutputHelper? helper) : base(helper)
    {
    }

    protected override Lucene.Util.Version[] GetVersions()
    {
        return new Lucene.Util.Version[]
        {
            Util.Version.LATEST
        };
    }

    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }
}
