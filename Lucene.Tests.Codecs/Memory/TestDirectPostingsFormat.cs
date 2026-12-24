using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Memory;

public class TestDirectPostingsFormat : BasePostingsFormatTestCase
{
    // TODO: randomize parameters
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new DirectPostingsFormat());
    protected override bool IsPostingsEnumReuseImplemented()
    {
        return false;
    }

    protected override Codec GetCodec()
    {
        return codec;
    }
}
