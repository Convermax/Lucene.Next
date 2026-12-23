using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

public class PrefetchableFlatVectorScorer : FlatVectorsScorer
{
    private readonly FlatVectorsScorer flatVectorsScorer;

    public PrefetchableFlatVectorScorer(FlatVectorsScorer flatVectorsScorer)
    {
        this.flatVectorsScorer = flatVectorsScorer;
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        return new PrefetchableRandomVectorScorerSupplier(
            flatVectorsScorer.GetRandomVectorScorerSupplier(similarityFunction, vectorValues),
            vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        return new PrefetchableRandomVectorScorer(
            (RandomVectorScorer.AbstractRandomVectorScorer)
                flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target));
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        return new PrefetchableRandomVectorScorer((RandomVectorScorer.AbstractRandomVectorScorer)flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target));
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        return new PrefetchableRandomVectorScorer(
            (RandomVectorScorer.AbstractRandomVectorScorer)
                flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target));
    }

    public override string ToString()
    {
        return "PrefetchableFlatVectorScorer()";
    }

    internal class PrefetchableRandomVectorScorerSupplier : RandomVectorScorerSupplier
    {
        private readonly RandomVectorScorerSupplier randomVectorScorerSupplier;
        private readonly KnnVectorValues vectorValues;

        public PrefetchableRandomVectorScorerSupplier(RandomVectorScorerSupplier randomVectorScorerSupplier, KnnVectorValues vectorValues)
        {
            this.randomVectorScorerSupplier = randomVectorScorerSupplier;
            this.vectorValues = vectorValues;
        }

        public UpdateableRandomVectorScorer Scorer()
        {
            return new PrefetchableUpdatableRandomVectorScorer(this.randomVectorScorerSupplier.Scorer(), vectorValues);
        }

        public RandomVectorScorerSupplier Copy()
        {
            return new PrefetchableRandomVectorScorerSupplier(randomVectorScorerSupplier.Copy(), vectorValues.Copy());
        }
    }

    internal class PrefetchableRandomVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer, RandomVectorScorer
    {
        private readonly RandomVectorScorer.AbstractRandomVectorScorer @delegate;

        public PrefetchableRandomVectorScorer(RandomVectorScorer.AbstractRandomVectorScorer @delegate)
            : base(@delegate.Values())
        {
            this.@delegate = @delegate;
        }

        public override float Score(int node)
        {
            return @delegate.Score(node);
        }

        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            Values().Prefetch(nodes, numNodes);
            return ((RandomVectorScorer)@delegate).BulkScore(nodes, scores, numNodes);
        }

        public override int MaxOrd()
        {
            return @delegate.MaxOrd();
        }

        public override int OrdToDoc(int ord)
        {
            return @delegate.OrdToDoc(ord);
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return @delegate.GetAcceptOrds(acceptDocs);
        }

        public override KnnVectorValues Values()
        {
            return @delegate.Values();
        }
    }

    internal class PrefetchableUpdatableRandomVectorScorer : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer, UpdateableRandomVectorScorer
    {
        private readonly UpdateableRandomVectorScorer @delegate;

        internal PrefetchableUpdatableRandomVectorScorer(UpdateableRandomVectorScorer @delegate, KnnVectorValues vectorValues)
            : base(vectorValues)
        {
            this.@delegate = @delegate;
        }

        public override void SetScoringOrdinal(int node)
        {
            @delegate.SetScoringOrdinal(node);
        }

        public override float Score(int node)
        {
            return @delegate.Score(node);
        }

        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            Values().Prefetch(nodes, numNodes);
            float max = float.NegativeInfinity;
            for (int i = 0; i < numNodes; i++)
            {
                scores[i] = Score(nodes[i]);
                max = Math.Max(max, scores[i]);
            }

            return max;
        }

        public override int MaxOrd()
        {
            return @delegate.MaxOrd();
        }

        public override int OrdToDoc(int ord)
        {
            return @delegate.OrdToDoc(ord);
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return @delegate.GetAcceptOrds(acceptDocs);
        }

        public override KnnVectorValues Values()
        {
            return base.Values();
        }
    }
}
