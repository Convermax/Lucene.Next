using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Tests.Index;

namespace Lucene.Search;

public class TestFloat16VectorSimilarityQuery : BaseVectorSimilarityQueryTestCase<short[], KnnFloat16VectorField, Float16VectorSimilarityQuery>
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

    internal override short[] GetRandomVector(int dim)
    {
        return BaseKnnVectorsFormatTestCase.RandomNormalizedFloat16Vector(dim);
    }

    internal override float Compare(short[] vector1, short[] vector2)
    {
        return function.Compare(vector1, vector2);
    }

    internal override bool CheckEquals(short[] vector1, short[] vector2)
    {
        return DummyArrays.Equals(vector1, vector2);
    }

    internal override KnnFloat16VectorField GetVectorField(string name, short[] vector, VectorSimilarityFunction function)
    {
        return new KnnFloat16VectorField(name, vector, function);
    }

    internal override Float16VectorSimilarityQuery GetVectorQuery(string field, short[] vector, float resultSimilarity, float decay, Query filter)
    {
        return new Float16VectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter);
    }

    internal override Float16VectorSimilarityQuery GetVectorQuery(string field, short[] vector, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy)
    {
        return new Float16VectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter, searchStrategy);
    }

    internal override Float16VectorSimilarityQuery GetThrowingVectorQuery(string field, short[] vector, float resultSimilarity, float decay, Query filter)
    {
        return new AnonymousFloat16VectorSimilarityQuery(field, vector, resultSimilarity, decay, filter);
    }

    private sealed class AnonymousFloat16VectorSimilarityQuery(string field, short[] vector, float resultSimilarity, float decay, Query filter) : Float16VectorSimilarityQuery.Adaptive(field, vector, resultSimilarity, decay, filter)
    {
        internal override VectorScorer CreateVectorScorer(LeafReaderContext context)
        {
            throw new NotSupportedException();
        }
    }
}
