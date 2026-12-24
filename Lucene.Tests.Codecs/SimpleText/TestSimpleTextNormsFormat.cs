using Lucene.Tests.Index;

namespace Lucene.Codecs.SimpleText;

public class TestSimpleTextNormsFormat : BaseNormsFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
