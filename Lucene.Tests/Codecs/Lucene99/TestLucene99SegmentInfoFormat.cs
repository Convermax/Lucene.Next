using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene99;

public class TestLucene99SegmentInfoFormat : BaseSegmentInfoFormatTestCase
{
    public TestLucene99SegmentInfoFormat(ITestOutputHelper? helper) : base(helper)
    {
    }

    protected override Version[] GetVersions()
    {
        return new Version[]
        {
            Version.Latest
        };
    }

    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }
}
