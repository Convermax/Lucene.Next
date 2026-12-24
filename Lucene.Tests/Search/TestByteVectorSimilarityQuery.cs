using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;

namespace Lucene.Search;

public class TestByteVectorSimilarityQuery : BaseVectorSimilarityQueryTestCase<byte[], KnnByteVectorField, ByteVectorSimilarityQuery>
{
    public override void SetUp()
    {
        base.SetUp();
        vectorField = GetType().GetSimpleName() + ":VectorField";
        idField = GetType().GetSimpleName() + ":IdField";
        function = VectorSimilarityFunction.EUCLIDEAN;
        numDocs = AtLeast(100);
        dim = AtLeast(5);
    }

    internal override byte[] GetRandomVector(int dim)
    {
        return TestVectorUtil.RandomVectorBytes(dim);
    }

    internal override float Compare(byte[] vector1, byte[] vector2)
    {
        return function.Compare(vector1, vector2);
    }

    internal override bool CheckEquals(byte[] vector1, byte[] vector2)
    {
        return DummyArrays.Equals(vector1, vector2);
    }

    internal override KnnByteVectorField GetVectorField(string name, byte[] vector, VectorSimilarityFunction function)
    {
        return new KnnByteVectorField(name, vector, function);
    }

    internal override ByteVectorSimilarityQuery GetVectorQuery(string field, byte[] vector, float resultSimilarity, float decay, Query filter)
    {
        return new ByteVectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter);
    }

    internal override ByteVectorSimilarityQuery GetVectorQuery(string field, byte[] vector, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy)
    {
        return new ByteVectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter, searchStrategy);
    }

    internal override ByteVectorSimilarityQuery GetThrowingVectorQuery(string field, byte[] vector, float resultSimilarity, float decay, Query filter)
    {
        return new AnonymousByteVectorSimilarityQuery(field, vector, resultSimilarity, decay, filter);
    }

    private sealed class AnonymousByteVectorSimilarityQuery : ByteVectorSimilarityQuery.Adaptive
    {
        public AnonymousByteVectorSimilarityQuery(string field, byte[] target, float traversalSimilarity, float resultSimilarity, Query filter) : base(field, target, traversalSimilarity, resultSimilarity, filter)
        {
        }

        internal override VectorScorer CreateVectorScorer(LeafReaderContext context)
        {
            throw new NotSupportedException();
        }
    }
}
