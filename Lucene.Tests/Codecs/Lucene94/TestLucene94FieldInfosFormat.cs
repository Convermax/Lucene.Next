using J2N;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene94;

public class TestLucene94FieldInfosFormat : BaseFieldInfoFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }

    // Ensures that all expected vector similarity functions are translatable
    // in the format.
    public virtual void TestVectorSimilarityFuncs()
    {
        // This does not necessarily have to be all similarity functions, but
        // differences should be considered carefully.
        var expectedValues = DummyArrays.Stream(Enum.GetValues<VectorSimilarityFunction>()).ToList();
        AssertEquals(Lucene94FieldInfosFormat.SIMILARITY_FUNCTIONS, expectedValues);
    }
}
