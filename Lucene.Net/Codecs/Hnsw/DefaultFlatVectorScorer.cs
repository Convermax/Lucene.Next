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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Hnsw;
public class DefaultFlatVectorScorer : FlatVectorsScorer
{
    public static readonly DefaultFlatVectorScorer INSTANCE = new DefaultFlatVectorScorer();
    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, RandomAccessVectorValues vectorValues)
    {
        if (vectorValues is RandomAccessVectorValues.Floats floatVectorValues)
        {
            return new FloatScoringSupplier(floatVectorValues, similarityFunction);
        }
        else if (vectorValues is RandomAccessVectorValues.Bytes byteVectorValues)
        {
            return new ByteScoringSupplier(byteVectorValues, similarityFunction);
        }

        throw new ArgumentException("vectorValues must be an instance of RandomAccessVectorValues.Floats or RandomAccessVectorValues.Bytes");
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, RandomAccessVectorValues vectorValues, float[] target)
    {
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
        }

        return new FloatVectorScorer((RandomAccessVectorValues.Floats)(vectorValues), target, similarityFunction);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, RandomAccessVectorValues vectorValues, byte[] target)
    {
        if (target.Length != vectorValues.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + vectorValues.Dimension());
        }

        return new ByteVectorScorer((RandomAccessVectorValues.Bytes)(vectorValues), target, similarityFunction);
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
        private readonly RandomAccessVectorValues.Bytes vectors;
        private readonly RandomAccessVectorValues.Bytes vectors1;
        private readonly RandomAccessVectorValues.Bytes vectors2;
        private readonly VectorSimilarityFunction similarityFunction;
        private ByteScoringSupplier(RandomAccessVectorValues.Bytes vectors, VectorSimilarityFunction similarityFunction)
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

            private readonly Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues vectors;
            private readonly ByteScoringSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer(Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues vectors, ByteScoringSupplier pclass, int ord) : base(vectors)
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
    }

    /// <summary>
    /// RandomVectorScorerSupplier for Float vector
    /// </summary>
    private sealed class FloatScoringSupplier : RandomVectorScorerSupplier
    {
        private readonly RandomAccessVectorValues.Floats vectors;
        private readonly RandomAccessVectorValues.Floats vectors1;
        private readonly RandomAccessVectorValues.Floats vectors2;
        private readonly VectorSimilarityFunction similarityFunction;
        private FloatScoringSupplier(RandomAccessVectorValues.Floats vectors, VectorSimilarityFunction similarityFunction)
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

            private readonly Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues vectors;
            private readonly FloatScoringSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer1(Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues vectors, FloatScoringSupplier pclass, int ord) : base(vectors)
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
    }

    /// <summary>
    /// A {@link RandomVectorScorer} for float vectors.
    /// </summary>
    private class FloatVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly RandomAccessVectorValues.Floats values;
        private readonly float[] query;
        private readonly VectorSimilarityFunction similarityFunction;
        public FloatVectorScorer(RandomAccessVectorValues.Floats values, float[] query, VectorSimilarityFunction similarityFunction) : base(values)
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
        private readonly RandomAccessVectorValues.Bytes values;
        private readonly byte[] query;
        private readonly VectorSimilarityFunction similarityFunction;
        public ByteVectorScorer(RandomAccessVectorValues.Bytes values, byte[] query, VectorSimilarityFunction similarityFunction) : base(values)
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