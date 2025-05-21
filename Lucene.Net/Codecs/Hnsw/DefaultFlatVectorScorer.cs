using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Codecs.Hnsw;
public class DefaultFlatVectorScorer : FlatVectorsScorer
{
    public static readonly DefaultFlatVectorScorer INSTANCE = new DefaultFlatVectorScorer();
    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        switch (vectorValues.GetEncoding())
        {
            case FLOAT32:
            {
                return new FloatScoringSupplier((FloatVectorValues)(vectorValues), similarityFunction);
            }

            case BYTE:
            {
                return new ByteScoringSupplier((ByteVectorValues)(vectorValues), similarityFunction);
            }
        }

        throw new ArgumentException("vectorValues must be an instance of FloatVectorValues or ByteVectorValues, got a " + vectorValues.GetType().GetName());
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        if (!(vectorValues is FloatVectorValues))
            Debug.Fail("vectorValuesisFloatVectorValues");
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
        }

        return new FloatVectorScorer((FloatVectorValues)(vectorValues), target, similarityFunction);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        if (!(vectorValues is ByteVectorValues))
            Debug.Fail("vectorValuesisByteVectorValues");
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
        }

        return new ByteVectorScorer((ByteVectorValues)(vectorValues), target, similarityFunction);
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
        private readonly ByteVectorValues vectors1;
        private readonly ByteVectorValues vectors2;
        private readonly VectorSimilarityFunction similarityFunction;
        private ByteScoringSupplier(ByteVectorValues vectors, VectorSimilarityFunction similarityFunction)
        {
            this.vectors = vectors;
            vectors1 = vectors.Copy();
            vectors2 = vectors.Copy();
            this.similarityFunction = similarityFunction;
        }

        public RandomVectorScorer Scorer(int ord)
        {
            return new AnonymousAbstractRandomVectorScorer(vectors, this, ord);
        }

        private sealed class AnonymousAbstractRandomVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
        {
            public override float Score(int node)
            {
                return this.pclass.similarityFunction.Compare(this.pclass.vectors1.VectorValue(ord), this.pclass.vectors2.VectorValue(node));
            }

            private readonly Org.Apache.Lucene.Index.KnnVectorValues vectors;
            private readonly ByteScoringSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer(Org.Apache.Lucene.Index.KnnVectorValues vectors, ByteScoringSupplier pclass, int ord) : base(vectors)
            {
                this.vectors = vectors;
                this.pclass = pclass;
                this.ord = ord;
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
        private readonly FloatVectorValues vectors1;
        private readonly FloatVectorValues vectors2;
        private readonly VectorSimilarityFunction similarityFunction;
        private FloatScoringSupplier(FloatVectorValues vectors, VectorSimilarityFunction similarityFunction)
        {
            this.vectors = vectors;
            vectors1 = vectors.Copy();
            vectors2 = vectors.Copy();
            this.similarityFunction = similarityFunction;
        }

        public RandomVectorScorer Scorer(int ord)
        {
            return new AnonymousAbstractRandomVectorScorer1(vectors, this, ord);
        }

        private sealed class AnonymousAbstractRandomVectorScorer1 : RandomVectorScorer.AbstractRandomVectorScorer
        {
            public override float Score(int node)
            {
                return this.pclass.similarityFunction.Compare(this.pclass.vectors1.VectorValue(ord), this.pclass.vectors2.VectorValue(node));
            }

            private readonly Org.Apache.Lucene.Index.KnnVectorValues vectors;
            private readonly FloatScoringSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer1(Org.Apache.Lucene.Index.KnnVectorValues vectors, FloatScoringSupplier pclass, int ord) : base(vectors)
            {
                this.vectors = vectors;
                this.pclass = pclass;
                this.ord = ord;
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