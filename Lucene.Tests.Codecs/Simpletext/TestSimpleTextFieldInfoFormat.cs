using Lucene.Tests.Index;

namespace Lucene.Codecs.Simpletext;

public class TestSimpleTextFieldInfoFormat : BaseFieldInfoFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }
}
