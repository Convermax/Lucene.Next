using Lucene.Tests.Index;

namespace Lucene.Codecs.Simpletext;

public class TestSimpleTextTermVectorsFormat : BaseTermVectorsFormatTestCase
{
    protected override Type GetReadPastLastPositionExceptionClass()
    {
        return typeof(InvalidOperationException);
    }

    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }
}
