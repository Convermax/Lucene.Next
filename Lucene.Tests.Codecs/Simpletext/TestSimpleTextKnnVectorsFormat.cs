using J2N;
using Lucene.Index;
using Lucene.Tests.Index;

namespace Lucene.Codecs.Simpletext;

public class TestSimpleTextKnnVectorsFormat : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }

    protected override VectorEncoding RandomVectorEncoding()
    {
        return Random().NextBoolean() ? VectorEncoding.FLOAT32 : VectorEncoding.FLOAT16;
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
