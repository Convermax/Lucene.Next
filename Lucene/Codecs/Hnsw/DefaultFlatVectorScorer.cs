using Lucene.Index;
using Lucene.Util.Hnsw;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Codecs.Hnsw;
public class DefaultFlatVectorScorer : FlatVectorsScorer
{
    public static readonly DefaultFlatVectorScorer INSTANCE = new DefaultFlatVectorScorer();
    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        switch (vectorValues.GetEncoding())
        {
            case VectorEncoding.FLOAT32:
            {
                return new FloatScoringSupplier((FloatVectorValues)(vectorValues), similarityFunction);
            }

            break;
        case VectorEncoding.FLOAT16:
            {
                return new Float16ScoringSupplier((Float16VectorValues)vectorValues, similarityFunction);
            }

            case VectorEncoding.BYTE:
            {
                return new ByteScoringSupplier((ByteVectorValues)(vectorValues), similarityFunction);
            }
        }

        throw new ArgumentException("vectorValues must be an instance of FloatVectorValues or ByteVectorValues, got a " + vectorValues.GetType().GetName());
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (Asserts.Enabled && !(vectorValues is FloatVectorValues))
            throw new InvalidOperationException("vectorValuesisFloatVectorValues");
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
        }

        return new FloatVectorScorer((FloatVectorValues)(vectorValues), target, similarityFunction);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        if (Asserts.Enabled && !(vectorValues is ByteVectorValues))
            throw new InvalidOperationException("vectorValuesisByteVectorValues");
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
        }

        return new ByteVectorScorer((ByteVectorValues)(vectorValues), target, similarityFunction);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        if (Asserts.Enabled && !(vectorValues is Float16VectorValues))
            throw new InvalidOperationException("vectorValuesisFloat16VectorValues");
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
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
    private sealed class ByteScoringSupplier : RandomVectorScorerSupplier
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

        public UpdateableRandomVectorScorer Scorer()
        {
            byte[] vector = new byte[vectors.Dimension()];
            return new AnonymousAbstractUpdateableRandomVectorScorer(vectors, this, vector);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(this.pclass.targetVectors.VectorValue(node), 0, vector, 0, vector.Length);
            }

            public override float Score(int node)
            {
                return this.pclass.similarityFunction.Compare(vector, this.pclass.targetVectors.VectorValue(node));
            }

            private readonly Lucene.Index.KnnVectorValues vectors;
            private readonly ByteScoringSupplier pclass;
            private readonly byte[] vector;
            public AnonymousAbstractUpdateableRandomVectorScorer(Lucene.Index.KnnVectorValues vectors, ByteScoringSupplier pclass, byte[] vector) : base(vectors)
            {
                this.vectors = vectors;
                this.pclass = pclass;
                this.vector = vector;
            }
        }

        public RandomVectorScorerSupplier Copy()
        {
            return new ByteScoringSupplier(vectors, similarityFunction);
        }

        public override string ToString()
        {
            return "ByteScoringSupplier(similarityFunction=" + similarityFunction + ")";
        }
    }

    /// <summary>
    /// RandomVectorScorerSupplier for Float vector
    /// </summary>
    private sealed class FloatScoringSupplier : RandomVectorScorerSupplier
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

        public UpdateableRandomVectorScorer Scorer()
        {
            float[] vector = new float[vectors.Dimension()];
            return new AnonymousAbstractUpdateableRandomVectorScorer1(vectors, this, vector);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer1 : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            public override float Score(int node)
            {
                return this.pclass.similarityFunction.Compare(vector, this.pclass.targetVectors.VectorValue(node));
            }

            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(this.pclass.targetVectors.VectorValue(node), 0, vector, 0, vector.Length);
            }

            private readonly Lucene.Index.KnnVectorValues vectors;
            private readonly FloatScoringSupplier pclass;
            private readonly float[] vector;
            public AnonymousAbstractUpdateableRandomVectorScorer1(Lucene.Index.KnnVectorValues vectors, FloatScoringSupplier pclass, float[] vector) : base(vectors)
            {
                this.vectors = vectors;
                this.pclass = pclass;
                this.vector = vector;
            }
        }

        public RandomVectorScorerSupplier Copy()
        {
            return new FloatScoringSupplier(vectors, similarityFunction);
        }

        public override string ToString()
        {
            return "FloatScoringSupplier(similarityFunction=" + similarityFunction + ")";
        }
    }

    private sealed class Float16ScoringSupplier : RandomVectorScorerSupplier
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

        public UpdateableRandomVectorScorer Scorer()
        {
            short[] vector = new short[vectors.Dimension()];
            return new AnonymousUpdateableRandomVectorScorer2(this, vector);
        }

        private sealed class AnonymousUpdateableRandomVectorScorer2(Float16ScoringSupplier pclass, short[] vector) : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer(pclass.vectors)
        {
            public override float Score(int node)
            {
                return pclass.similarityFunction.Compare(vector, pclass.targetVectors.VectorValue(node));
            }

            public override void SetScoringOrdinal(int node)
            {
                Array.Copy(pclass.targetVectors.VectorValue(node), 0, vector, 0, vector.Length);
            }
        }

        public RandomVectorScorerSupplier Copy()
        {
            return new Float16ScoringSupplier(vectors, similarityFunction);
        }

        public override string ToString()
        {
            return "Float16ScoringSupplier(similarityFunction=" + similarityFunction + ")";
        }
    }

    /// <summary>
    /// A {@link RandomVectorScorer} for float vectors.
    /// </summary>
    private class FloatVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly FloatVectorValues values;
        private readonly float[] query;
        private readonly VectorSimilarityFunction similarityFunction;
        public FloatVectorScorer(FloatVectorValues values, float[] query, VectorSimilarityFunction similarityFunction) : base(values)
        {
            this.values = values;
            this.query = query;
            this.similarityFunction = similarityFunction;
        }

        public override float Score(int node)
        {
            return similarityFunction.Compare(query, values.VectorValue(node));
        }
    }

    private class Float16VectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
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
            return similarityFunction.Compare(query, values.VectorValue(node));
        }
    }

    /// <summary>
    /// A {@link RandomVectorScorer} for byte vectors.
    /// </summary>
    private class ByteVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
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
            return similarityFunction.Compare(query, values.VectorValue(node));
        }
    }
}