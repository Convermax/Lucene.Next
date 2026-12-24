using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;

namespace Lucene.Search;

public class TestFloatVectorSimilarityQuery : BaseVectorSimilarityQueryTestCase<float[], KnnFloatVectorField, FloatVectorSimilarityQuery>
{
    public TestFloatVectorSimilarityQuery()
    {
        vectorField = GetType().GetSimpleName() + ":VectorField";
        idField = GetType().GetSimpleName() + ":IdField";
        function = VectorSimilarityFunction.EUCLIDEAN;
        numDocs = AtLeast(100);
        dim = AtLeast(5);
    }

    internal override float[] GetRandomVector(int dim)
    {
        return TestVectorUtil.RandomVector(dim);
    }

    internal override float Compare(float[] vector1, float[] vector2)
    {
        return function.Compare(vector1, vector2);
    }

    internal override bool CheckEquals(float[] vector1, float[] vector2)
    {
        return DummyArrays.Equals(vector1, vector2);
    }

    internal override KnnFloatVectorField GetVectorField(string name, float[] vector, VectorSimilarityFunction function)
    {
        return new KnnFloatVectorField(name, vector, function);
    }

    internal override FloatVectorSimilarityQuery GetVectorQuery(string field, float[] vector, float resultSimilarity, float decay, Query filter)
    {
        return new FloatVectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter);
    }

    internal override FloatVectorSimilarityQuery GetVectorQuery(string field, float[] vector, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy)
    {
        return new FloatVectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter, searchStrategy);
    }

    internal override FloatVectorSimilarityQuery GetThrowingVectorQuery(string field, float[] vector, float resultSimilarity, float decay, Query filter)
    {
        return new AnonymousFloatVectorSimilarityQuery(field, vector, resultSimilarity, decay, filter);
    }

    private sealed class AnonymousFloatVectorSimilarityQuery : FloatVectorSimilarityQuery.Adaptive
    {
        public AnonymousFloatVectorSimilarityQuery(string field, float[] target, float traversalSimilarity, float resultSimilarity, Query filter) : base(field, target, traversalSimilarity, resultSimilarity, filter)
        {
        }

        internal override VectorScorer CreateVectorScorer(LeafReaderContext context)
        {
            throw new NotSupportedException();
        }
    }
}
