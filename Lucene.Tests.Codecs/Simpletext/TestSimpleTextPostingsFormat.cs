using Lucene.Tests.Index;

namespace Lucene.Codecs.Simpletext;

[Nightly]
public class TestSimpleTextPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
