using Lucene.Index;
using Lucene.Tests.Index;

namespace Lucene.Codecs.SimpleText;

public class TestSimpleTextKnnVectorsFormat : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }

    protected override VectorEncoding RandomVectorEncoding()
    {
        return Random().NextBoolean() ? VectorEncoding.Float32 : VectorEncoding.Float16;
    }

    public override void TestRandomBytes()
    {
    }

    public override void TestSortedIndexBytes()
    {
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}
