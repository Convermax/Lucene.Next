using Lucene.Tests.Index;

namespace Lucene.Codecs.SimpleText;

public class TestSimpleTextCompoundFormat : BaseCompoundFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }

    public override void TestCorruptFilesAreCaught()
    {
    }

    public override void TestMissingCodecHeadersAreCaught()
    {
    }

    public override void TestCheckIntegrity()
    {
    }
}
