using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Bitvectors;
public class FlatBitVectorsScorer : FlatVectorsScorer
{
    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, RandomAccessVectorValues vectorValues)
    {
        if (vectorValues is RandomAccessVectorValues.Bytes byteVectorValues)
        {
            return new BitRandomVectorScorerSupplier(byteVectorValues);
        }

        throw new ArgumentException("vectorValues must be an instance of RandomAccessVectorValues.Bytes");
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, RandomAccessVectorValues vectorValues, float[] target)
    {
        throw new ArgumentException("bit vectors do not support float[] targets");
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, RandomAccessVectorValues vectorValues, byte[] target)
    {
        if (vectorValues is RandomAccessVectorValues.Bytes byteVectorValues)
        {
            return new BitRandomVectorScorer(byteVectorValues, target);
        }

        throw new ArgumentException("vectorValues must be an instance of RandomAccessVectorValues.Bytes");
    }

    internal class BitRandomVectorScorer : RandomVectorScorer
    {
        private readonly RandomAccessVectorValues.Bytes vectorValues;
        private readonly int bitDimensions;
        private readonly byte[] query;
        internal BitRandomVectorScorer(RandomAccessVectorValues.Bytes vectorValues, byte[] query)
        {
            this.query = query;
            this.bitDimensions = vectorValues.Dimension() * (sizeof(byte) * 8);
            this.vectorValues = vectorValues;
        }

        public virtual float Score(int node)
        {
            return (bitDimensions - VectorUtil.XorBitCount(query, vectorValues.VectorValue(node))) / (float)(bitDimensions);
        }

        public virtual int MaxOrd()
        {
            return vectorValues.Count();
        }

        public virtual int OrdToDoc(int ord)
        {
            return vectorValues.OrdToDoc(ord);
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            return vectorValues.GetAcceptOrds(acceptDocs);
        }
    }

    internal class BitRandomVectorScorerSupplier : RandomVectorScorerSupplier
    {
        protected readonly RandomAccessVectorValues.Bytes vectorValues;
        protected readonly RandomAccessVectorValues.Bytes vectorValues1;
        protected readonly RandomAccessVectorValues.Bytes vectorValues2;
        public BitRandomVectorScorerSupplier(RandomAccessVectorValues.Bytes vectorValues)
        {
            this.vectorValues = vectorValues;
            this.vectorValues1 = vectorValues.Copy();
            this.vectorValues2 = vectorValues.Copy();
        }

        public virtual RandomVectorScorer Scorer(int ord)
        {
            byte[] query = vectorValues1.VectorValue(ord);
            return new BitRandomVectorScorer(vectorValues2, query);
        }

        public virtual RandomVectorScorerSupplier Copy()
        {
            return new BitRandomVectorScorerSupplier(vectorValues.Copy());
        }
    }

    public override string ToString()
    {
        return "FlatBitVectorsScorer()";
    }
}
