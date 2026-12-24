using Lucene.Tests.Index;

namespace Lucene.Codecs.SimpleText;

public class TestSimpleTextLiveDocsFormat : BaseLiveDocsFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
