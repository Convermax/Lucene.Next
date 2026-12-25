using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.BitVectors;

/// <summary>
/// A bit vector scorer for scoring byte vectors.
/// </summary>
public class FlatBitVectorsScorer : IFlatVectorsScorer
{
    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        if (vectorValues is ByteVectorValues byteVectorValues)
        {
            return new BitRandomVectorScorerSupplier(byteVectorValues);
        }

        throw new ArgumentException("vectorValues must be an instance of ByteVectorValues");
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        throw new ArgumentException("bit vectors do not support float[] targets");
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        if (vectorValues is ByteVectorValues byteVectorValues)
        {
            return new BitRandomVectorScorer(byteVectorValues, target);
        }

        throw new ArgumentException("vectorValues must be an instance of ByteVectorValues");
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        throw new ArgumentException("bit vectors do not support short[] targets");
    }

    internal class BitRandomVectorScorer : IUpdateableRandomVectorScorer, IHasKnnVectorValues
    {
        private readonly ByteVectorValues vectorValues;
        private readonly int bitDimensions;
        private readonly byte[] query;
        internal BitRandomVectorScorer(ByteVectorValues vectorValues, byte[] query)
        {
            this.query = query;
            this.bitDimensions = vectorValues.Dimension() * (sizeof(byte) * 8);
            this.vectorValues = vectorValues;
        }

        public virtual float Score(int node)
        {
            return (bitDimensions - VectorUtil.XorBitCount(query, vectorValues.VectorValue(node))) / (float)bitDimensions;
        }

        public virtual int MaxOrd()
        {
            return vectorValues.Size();
        }

        public virtual void SetScoringOrdinal(int node)
        {
            Array.Copy(vectorValues.VectorValue(node), 0, query, 0, query.Length);
        }

        public virtual int OrdToDoc(int ord)
        {
            return vectorValues.OrdToDoc(ord);
        }

        public virtual IBits GetAcceptOrds(IBits acceptDocs)
        {
            return vectorValues.GetAcceptOrds(acceptDocs);
        }

        public virtual KnnVectorValues Values()
        {
            return vectorValues;
        }
    }

    internal class BitRandomVectorScorerSupplier : IRandomVectorScorerSupplier
    {
        protected readonly ByteVectorValues vectorValues;
        protected readonly ByteVectorValues targetVectors;
        public BitRandomVectorScorerSupplier(ByteVectorValues vectorValues)
        {
            this.vectorValues = vectorValues;
            this.targetVectors = vectorValues.Copy();
        }

        public virtual IUpdateableRandomVectorScorer Scorer()
        {
            byte[] query = new byte[vectorValues.Dimension()];
            return new BitRandomVectorScorer(vectorValues, query);
        }

        public virtual IRandomVectorScorerSupplier Copy()
        {
            return new BitRandomVectorScorerSupplier(vectorValues);
        }
    }

    public override string ToString()
    {
        return "FlatBitVectorsScorer()";
    }
}
