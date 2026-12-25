using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Default scalar quantized implementation of <see cref="IFlatVectorsScorer"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ScalarQuantizedVectorScorer : IFlatVectorsScorer
{
    public static float QuantizeQuery(float[] query, byte[] quantizedQuery, VectorSimilarityFunction similarityFunction, ScalarQuantizer scalarQuantizer)
    {
        float[] processedQuery = similarityFunction switch
        {
            VectorSimilarityFunction.Euclidean or VectorSimilarityFunction.DotProduct or VectorSimilarityFunction.MaximumInnerProduct => query,
            VectorSimilarityFunction.Cosine => QueryCopy(query)
        };
        return scalarQuantizer.Quantize(processedQuery, quantizedQuery, similarityFunction);
    }

    private static float[] QueryCopy(float[] query)
    {
        float[] queryCopy = ArrayUtil.CopyArray(query);
        VectorUtil.L2normalize(queryCopy);
        return queryCopy;
    }

    private readonly IFlatVectorsScorer nonQuantizedDelegate;
    public ScalarQuantizedVectorScorer(IFlatVectorsScorer flatVectorsScorer)
    {
        nonQuantizedDelegate = flatVectorsScorer;
    }

    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is LegacyQuantizedByteVectorValues quantizedByteVectorValues)
        {
            return new ScalarQuantizedRandomVectorScorerSupplier(similarityFunction, quantizedByteVectorValues.GetScalarQuantizer(), quantizedByteVectorValues);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorerSupplier(similarityFunction, vectorValues);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (vectorValues is LegacyQuantizedByteVectorValues quantizedByteVectorValues)
        {
            ScalarQuantizer scalarQuantizer = quantizedByteVectorValues.GetScalarQuantizer();
            byte[] targetBytes = new byte[target.Length];
            float offsetCorrection = QuantizeQuery(target, targetBytes, similarityFunction, scalarQuantizer);
            IScalarQuantizedVectorSimilarity scalarQuantizedVectorSimilarity = IScalarQuantizedVectorSimilarity.FromVectorSimilarity(similarityFunction, scalarQuantizer.GetConstantMultiplier(), scalarQuantizer.GetBits());
            return new AnonymousAbstractRandomVectorScorer(quantizedByteVectorValues, scalarQuantizedVectorSimilarity, targetBytes, offsetCorrection);
        }

        // It is possible to get to this branch during initial indexing and flush
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    private sealed class AnonymousAbstractRandomVectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer
    {
        public override float Score(int node)
        {
            byte[] nodeVector = quantizedByteVectorValues.VectorValue(node);
            float nodeOffset = quantizedByteVectorValues.GetScoreCorrectionConstant(node);
            return scalarQuantizedVectorSimilarity.Score(targetBytes, offsetCorrection, nodeVector, nodeOffset);
        }

        private readonly LegacyQuantizedByteVectorValues quantizedByteVectorValues;
        private readonly IScalarQuantizedVectorSimilarity scalarQuantizedVectorSimilarity;
        private readonly byte[] targetBytes;
        private readonly float offsetCorrection;
        public AnonymousAbstractRandomVectorScorer(LegacyQuantizedByteVectorValues quantizedByteVectorValues, IScalarQuantizedVectorSimilarity scalarQuantizedVectorSimilarity, byte[] targetBytes, float offsetCorrection) : base(quantizedByteVectorValues)
        {
            this.quantizedByteVectorValues = quantizedByteVectorValues;
            this.scalarQuantizedVectorSimilarity = scalarQuantizedVectorSimilarity;
            this.targetBytes = targetBytes;
            this.offsetCorrection = offsetCorrection;
        }
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        return nonQuantizedDelegate.GetRandomVectorScorer(similarityFunction, vectorValues, target);
    }

    public override string ToString()
    {
        return "ScalarQuantizedVectorScorer(" + "nonQuantizedDelegate=" + nonQuantizedDelegate + ')';
    }

    /// <summary>
    /// Quantized vector scorer supplier
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class ScalarQuantizedRandomVectorScorerSupplier : IRandomVectorScorerSupplier
    {
        private readonly LegacyQuantizedByteVectorValues values;
        private readonly IScalarQuantizedVectorSimilarity similarity;
        private readonly VectorSimilarityFunction vectorSimilarityFunction;
        public ScalarQuantizedRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, ScalarQuantizer scalarQuantizer, LegacyQuantizedByteVectorValues values)
        {
            this.similarity = IScalarQuantizedVectorSimilarity.FromVectorSimilarity(similarityFunction, scalarQuantizer.GetConstantMultiplier(), scalarQuantizer.GetBits());
            this.values = values;
            this.vectorSimilarityFunction = similarityFunction;
        }

        private ScalarQuantizedRandomVectorScorerSupplier(IScalarQuantizedVectorSimilarity similarity, VectorSimilarityFunction vectorSimilarityFunction, LegacyQuantizedByteVectorValues values)
        {
            this.similarity = similarity;
            this.values = values;
            this.vectorSimilarityFunction = vectorSimilarityFunction;
        }

        public virtual IUpdateableRandomVectorScorer Scorer()
        {
            LegacyQuantizedByteVectorValues vectorsCopy = values.Copy();
            byte[] queryVector = new byte[values.Dimension()];
            return new AnonymousAbstractUpdateableRandomVectorScorer(this, vectorsCopy, queryVector);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            internal float queryOffset = 0;
            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(vectorsCopy.VectorValue(node), 0, queryVector, 0, queryVector.Length);
                queryOffset = vectorsCopy.GetScoreCorrectionConstant(node);
            }

            public override float Score(int node)
            {
                byte[] nodeVector = vectorsCopy.VectorValue(node);
                float nodeOffset = vectorsCopy.GetScoreCorrectionConstant(node);
                return this.pclass.similarity.Score(queryVector, queryOffset, nodeVector, nodeOffset);
            }

            private readonly ScalarQuantizedRandomVectorScorerSupplier pclass;
            private readonly LegacyQuantizedByteVectorValues vectorsCopy;
            private readonly byte[] queryVector;
            public AnonymousAbstractUpdateableRandomVectorScorer(ScalarQuantizedRandomVectorScorerSupplier pclass, LegacyQuantizedByteVectorValues vectorsCopy, byte[] queryVector) : base(vectorsCopy)
            {
                this.pclass = pclass;
                this.vectorsCopy = vectorsCopy;
                this.queryVector = queryVector;
            }
        }

        public virtual IRandomVectorScorerSupplier Copy()
        {
            return new ScalarQuantizedRandomVectorScorerSupplier(similarity, vectorSimilarityFunction, values.Copy());
        }

        public override string ToString()
        {
            return "ScalarQuantizedRandomVectorScorerSupplier(vectorSimilarityFunction=" + vectorSimilarityFunction.Name() + ")";
        }
    }
}
