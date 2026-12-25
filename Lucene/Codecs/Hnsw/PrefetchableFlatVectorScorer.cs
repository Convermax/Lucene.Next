using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// <para>
/// A <see cref="IFlatVectorsScorer"/> wrapper that enables prefetching of vector data before scoring.
/// </para>
/// <para>
/// This implementation demonstrates how to use prefetch operations with KNN search to preload
/// vectors into memory before distance computations, potentially improving performance by reducing
/// memory access latency during bulk scoring operations.
/// </para>
/// <para>
/// The prefetching occurs in <see cref="Lucene.Codecs.Hnsw.PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorer.BulkScore"/> before delegating
/// to the underlying scorer.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class PrefetchableFlatVectorScorer : IFlatVectorsScorer
{
    private readonly IFlatVectorsScorer flatVectorsScorer;

    /// <summary>
    /// Constructs a new prefetchable scorer wrapper.
    /// </summary>
    /// <param name="flatVectorsScorer">the underlying scorer to delegate to</param>
    public PrefetchableFlatVectorScorer(IFlatVectorsScorer flatVectorsScorer)
    {
        this.flatVectorsScorer = flatVectorsScorer;
    }

    public virtual IRandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        return new PrefetchableRandomVectorScorerSupplier(
            flatVectorsScorer.GetRandomVectorScorerSupplier(similarityFunction, vectorValues),
            vectorValues);
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        return new PrefetchableRandomVectorScorer(
            (IRandomVectorScorer.AbstractRandomVectorScorer)
                flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target));
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        return new PrefetchableRandomVectorScorer((IRandomVectorScorer.AbstractRandomVectorScorer)flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target));
    }

    public virtual IRandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, short[] target)
    {
        return new PrefetchableRandomVectorScorer(
            (IRandomVectorScorer.AbstractRandomVectorScorer)
                flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target));
    }

    public override string ToString()
    {
        return "PrefetchableFlatVectorScorer()";
    }

    /// <summary>
    /// A supplier that wraps another <see cref="IRandomVectorScorerSupplier"/> to provide prefetchable
    /// scorers.
    /// </summary>
    internal class PrefetchableRandomVectorScorerSupplier : IRandomVectorScorerSupplier
    {
        private readonly IRandomVectorScorerSupplier randomVectorScorerSupplier;
        private readonly KnnVectorValues vectorValues;

        /// <summary>
        /// Constructs a new prefetchable scorer supplier.
        /// </summary>
        /// <param name="randomVectorScorerSupplier">the underlying scorer supplier to delegate to</param>
        /// <param name="vectorValues">the vector values for prefetching</param>
        public PrefetchableRandomVectorScorerSupplier(IRandomVectorScorerSupplier randomVectorScorerSupplier, KnnVectorValues vectorValues)
        {
            this.randomVectorScorerSupplier = randomVectorScorerSupplier;
            this.vectorValues = vectorValues;
        }

        public IUpdateableRandomVectorScorer Scorer()
        {
            return new PrefetchableUpdatableRandomVectorScorer(this.randomVectorScorerSupplier.Scorer(), vectorValues);
        }

        public IRandomVectorScorerSupplier Copy()
        {
            return new PrefetchableRandomVectorScorerSupplier(randomVectorScorerSupplier.Copy(), vectorValues.Copy());
        }
    }

    /// <summary>
    /// <para>
    /// A <see cref="IRandomVectorScorer"/> that prefetches vector data before bulk scoring operations.
    /// </para>
    /// <para>
    /// This scorer delegates all operations to an underlying scorer, but intercepts <c>BulkScore</c> to prefetch the required vectors before scoring.
    /// </para>
    /// </summary>
    internal class PrefetchableRandomVectorScorer : IRandomVectorScorer.AbstractRandomVectorScorer, IRandomVectorScorer
    {
        private readonly IRandomVectorScorer.AbstractRandomVectorScorer @delegate;

        /// <summary>
        /// Constructs a new prefetchable random vector scorer.
        /// </summary>
        /// <param name="delegate">the underlying scorer to delegate to</param>
        public PrefetchableRandomVectorScorer(IRandomVectorScorer.AbstractRandomVectorScorer @delegate)
            : base(@delegate.Values())
        {
            this.@delegate = @delegate;
        }

        public override float Score(int node)
        {
            return @delegate.Score(node);
        }

        /// <summary>
        /// <para>
        /// Scores multiple nodes with prefetching optimization.
        /// </para>
        /// <para>
        /// Prefetches vector data before delegating to the underlying scorer for improved
        /// performance.
        /// </para>
        /// </summary>
        /// <param name="nodes">array of node ordinals to score</param>
        /// <param name="scores">output array for computed scores</param>
        /// <param name="numNodes">number of nodes to score</param>
        /// <returns>the maximum score computed</returns>
        /// <exception cref="IOException">if an I/O error occurs</exception>
        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            Values().Prefetch(nodes, numNodes);
            return ((IRandomVectorScorer)@delegate).BulkScore(nodes, scores, numNodes);
        }

        public override int MaxOrd()
        {
            return @delegate.MaxOrd();
        }

        public override int OrdToDoc(int ord)
        {
            return @delegate.OrdToDoc(ord);
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return @delegate.GetAcceptOrds(acceptDocs);
        }

        public override KnnVectorValues Values()
        {
            return @delegate.Values();
        }
    }

    /// <summary>
    /// <para>
    /// An updateable random vector scorer that prefetches vector data before bulk scoring.
    /// </para>
    /// <para>
    /// This scorer wraps an <see cref="IUpdateableRandomVectorScorer"/> and adds prefetching capability to
    /// improve performance during bulk scoring operations.
    /// </para>
    /// </summary>
    internal class PrefetchableUpdatableRandomVectorScorer : IUpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer, IUpdateableRandomVectorScorer
    {
        private readonly IUpdateableRandomVectorScorer @delegate;

        /// <summary>
        /// Constructs a new prefetchable updateable scorer.
        /// </summary>
        /// <param name="delegate">the underlying scorer to delegate to</param>
        /// <param name="vectorValues">the vector values for prefetching</param>
        internal PrefetchableUpdatableRandomVectorScorer(IUpdateableRandomVectorScorer @delegate, KnnVectorValues vectorValues)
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

        /// <summary>
        /// <para>
        /// Scores multiple nodes with prefetching optimization.
        /// </para>
        /// <para>
        /// Prefetches vector data before performing bulk scoring.
        /// </para>
        /// </summary>
        /// <param name="nodes">array of node ordinals to score</param>
        /// <param name="scores">output array for computed scores</param>
        /// <param name="numNodes">number of nodes to score</param>
        /// <returns>the maximum score computed</returns>
        /// <exception cref="IOException">if an I/O error occurs</exception>
        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            Values().Prefetch(nodes, numNodes);
            return ((IRandomVectorScorer)@delegate).BulkScore(nodes, scores, numNodes);
        }

        public override int MaxOrd()
        {
            return @delegate.MaxOrd();
        }

        public override int OrdToDoc(int ord)
        {
            return @delegate.OrdToDoc(ord);
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return @delegate.GetAcceptOrds(acceptDocs);
        }

        public override KnnVectorValues Values()
        {
            return base.Values();
        }
    }
}
