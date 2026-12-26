using Lucene.Index;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Default implementation of <see cref="IFlatVectorsScorer"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DefaultFlatVectorScorer : IFlatVectorsScorer
{
    public static readonly DefaultFlatVectorScorer Instance = new DefaultFlatVectorScorer();
    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        switch (vectorValues.Encoding)
        {
            case VectorEncoding.Float32:
                {
                    return new FloatScoringSupplier((FloatVectorValues)vectorValues, similarityFunction);
                }

            case VectorEncoding.Float16:
                {
                    return new Float16ScoringSupplier((Float16VectorValues)vectorValues, similarityFunction);
                }

            case VectorEncoding.Byte:
                {
                    return new ByteScoringSupplier((ByteVectorValues)vectorValues, similarityFunction);
                }
        }

        throw new ArgumentException("vectorValues must be an instance of FloatVectorValues or ByteVectorValues, got a " + vectorValues.GetType().GetName());
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (Asserts.Enabled && !(vectorValues is FloatVectorValues))
            throw new InvalidOperationException("vectorValuesisFloatVectorValues");
        if (target.Length != vectorValues.Dimension)
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension);
        }

        return new FloatVectorScorer((FloatVectorValues)vectorValues, target, similarityFunction);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        if (Asserts.Enabled && !(vectorValues is ByteVectorValues))
            throw new InvalidOperationException("vectorValuesisByteVectorValues");
        if (target.Length != vectorValues.Dimension)
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension);
        }

        return new ByteVectorScorer((ByteVectorValues)vectorValues, target, similarityFunction);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        if (Asserts.Enabled && !(vectorValues is Float16VectorValues))
            throw new InvalidOperationException("vectorValuesisFloat16VectorValues");
        if (target.Length != vectorValues.Dimension)
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension);
        }

        return new Float16VectorScorer((Float16VectorValues)vectorValues, target, similarityFunction);
    }

    public override string ToString()
    {
        return "DefaultFlatVectorScorer()";
    }

    /// <summary>
    /// RandomVectorScorerSupplier for bytes vector
    /// </summary>
    private sealed class ByteScoringSupplier : IRandomVectorScorerSupplier
    {
        private readonly ByteVectorValues vectors;
        private readonly ByteVectorValues targetVectors;
        private readonly VectorSimilarityFunction similarityFunction;
        internal ByteScoringSupplier(ByteVectorValues vectors, VectorSimilarityFunction similarityFunction)
        {
            this.vectors = vectors;
            targetVectors = vectors.Copy();
            this.similarityFunction = similarityFunction;
        }

        public IUpdateableRandomVectorScorer GetScorer()
        {
            byte[] vector = new byte[vectors.Dimension];
            return new AnonymousAbstractUpdateableRandomVectorScorer(vectors, this, vector);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(this.pclass.targetVectors.GetVectorValue(node), 0, vector, 0, vector.Length);
            }

            public override float Score(int node)
            {
                return this.pclass.similarityFunction.Compare(vector, this.pclass.targetVectors.GetVectorValue(node));
            }

            private readonly ByteScoringSupplier pclass;
            private readonly byte[] vector;
            public AnonymousAbstractUpdateableRandomVectorScorer(KnnVectorValues vectors, ByteScoringSupplier pclass, byte[] vector) : base(vectors)
            {
                this.pclass = pclass;
                this.vector = vector;
            }
        }

        public IRandomVectorScorerSupplier Copy()
        {
            return new ByteScoringSupplier(vectors, similarityFunction);
        }

        public override string ToString()
        {
            return "ByteScoringSupplier(similarityFunction=" + similarityFunction.Name() + ")";
        }
    }

    /// <summary>
    /// RandomVectorScorerSupplier for Float vector
    /// </summary>
    private sealed class FloatScoringSupplier : IRandomVectorScorerSupplier
    {
        private readonly FloatVectorValues vectors;
        private readonly FloatVectorValues targetVectors;
        private readonly VectorSimilarityFunction similarityFunction;
        internal FloatScoringSupplier(FloatVectorValues vectors, VectorSimilarityFunction similarityFunction)
        {
            this.vectors = vectors;
            targetVectors = vectors.Copy();
            this.similarityFunction = similarityFunction;
        }

        public IUpdateableRandomVectorScorer GetScorer()
        {
            float[] vector = new float[vectors.Dimension];
            return new AnonymousAbstractUpdateableRandomVectorScorer1(vectors, this, vector);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer1 : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer, IUpdateableRandomVectorScorer
        {
            private readonly FloatsInMemory inMemory;

            public float BulkScore(int[] nodes, float[] scores, int numNodes)
            {
                return inMemory != null ? inMemory.BulkScore(nodes, scores, numNodes) : IRandomVectorScorer.DefaultBulkScore(this, nodes, scores, numNodes);
            }

            public override float Score(int node)
            {
                return this.pclass.similarityFunction.Compare(vector, this.pclass.targetVectors.GetVectorValue(node));
            }

            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(this.pclass.targetVectors.GetVectorValue(node), 0, vector, 0, vector.Length);
            }

            private readonly FloatScoringSupplier pclass;
            private readonly float[] vector;
            public AnonymousAbstractUpdateableRandomVectorScorer1(KnnVectorValues vectors, FloatScoringSupplier pclass, float[] vector) : base(vectors)
            {
                this.pclass = pclass;
                this.vector = vector;
                inMemory = pclass.targetVectors.HasArrays ? new FloatsInMemory(pclass.similarityFunction, pclass.targetVectors, vector) : null;
            }
        }

        public IRandomVectorScorerSupplier Copy()
        {
            return new FloatScoringSupplier(vectors, similarityFunction);
        }

        public override string ToString()
        {
            return "FloatScoringSupplier(similarityFunction=" + similarityFunction.Name() + ")";
        }
    }

    private sealed class Float16ScoringSupplier : IRandomVectorScorerSupplier
    {
        private readonly Float16VectorValues vectors;
        private readonly Float16VectorValues targetVectors;
        private readonly VectorSimilarityFunction similarityFunction;

        internal Float16ScoringSupplier(Float16VectorValues vectors, VectorSimilarityFunction similarityFunction)
        {
            this.vectors = vectors;
            targetVectors = vectors.Copy();
            this.similarityFunction = similarityFunction;
        }

        public IUpdateableRandomVectorScorer GetScorer()
        {
            short[] vector = new short[vectors.Dimension];
            return new AnonymousUpdateableRandomVectorScorer2(this, vector);
        }

        private sealed class AnonymousUpdateableRandomVectorScorer2(Float16ScoringSupplier pclass, short[] vector) : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer(pclass.vectors)
        {
            public override float Score(int node)
            {
                return pclass.similarityFunction.Compare(vector, pclass.targetVectors.GetVectorValue(node));
            }

            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(pclass.targetVectors.GetVectorValue(node), 0, vector, 0, vector.Length);
            }
        }

        public IRandomVectorScorerSupplier Copy()
        {
            return new Float16ScoringSupplier(vectors, similarityFunction);
        }

        public override string ToString()
        {
            return "Float16ScoringSupplier(similarityFunction=" + similarityFunction.Name() + ")";
        }
    }

    /// <summary>
    /// A <see cref="IRandomVectorScorer"/> for float vectors.
    /// </summary>
    private class FloatVectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer, IRandomVectorScorer
    {
        private readonly FloatVectorValues values;
        private readonly float[] query;
        private readonly VectorSimilarityFunction similarityFunction;
        private readonly FloatsInMemory inMemory;
        public FloatVectorScorer(FloatVectorValues values, float[] query, VectorSimilarityFunction similarityFunction) : base(values)
        {
            this.values = values;
            this.query = query;
            this.similarityFunction = similarityFunction;
            inMemory = values.HasArrays ? new FloatsInMemory(similarityFunction, values, query) : null;
        }

        public float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            return inMemory != null ? inMemory.BulkScore(nodes, scores, numNodes) : IRandomVectorScorer.DefaultBulkScore(this, nodes, scores, numNodes);
        }

        public override float Score(int node)
        {
            return similarityFunction.Compare(query, values.GetVectorValue(node));
        }
    }

    private class Float16VectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly Float16VectorValues values;
        private readonly short[] query;
        private readonly VectorSimilarityFunction similarityFunction;

        public Float16VectorScorer(Float16VectorValues values, short[] query, VectorSimilarityFunction similarityFunction) : base(values)
        {
            this.values = values;
            this.query = query;
            this.similarityFunction = similarityFunction;
        }

        public override float Score(int node)
        {
            return similarityFunction.Compare(query, values.GetVectorValue(node));
        }
    }

    /// <summary>
    /// A <see cref="IRandomVectorScorer"/> for byte vectors.
    /// </summary>
    private class ByteVectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly ByteVectorValues values;
        private readonly byte[] query;
        private readonly VectorSimilarityFunction similarityFunction;
        public ByteVectorScorer(ByteVectorValues values, byte[] query, VectorSimilarityFunction similarityFunction) : base(values)
        {
            this.values = values;
            this.query = query;
            this.similarityFunction = similarityFunction;
        }

        public override float Score(int node)
        {
            return similarityFunction.Compare(query, values.GetVectorValue(node));
        }
    }
}
