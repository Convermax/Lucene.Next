using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Memory;

public class TestFSTPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new FSTPostingsFormat());
    protected override Codec GetCodec()
    {
        return codec;
    }
}
