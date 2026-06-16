using Lucene.Index;
using Lucene.Util;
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
public class PrefetchableFlatVectorScorer : FlatVectorsScorer
{
    private readonly FlatVectorsScorer flatVectorsScorer;
    /// <summary>
    /// Constructs a new prefetchable scorer wrapper.
    /// </summary>
    /// <param name = "flatVectorsScorer">the underlying scorer to delegate to</param>
    public PrefetchableFlatVectorScorer(FlatVectorsScorer flatVectorsScorer)
    {
        this.flatVectorsScorer = flatVectorsScorer;
    }

    public virtual RandomVectorScorerSupplier GetRandomVectorScorerSupplier(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues)
    {
        return new PrefetchableRandomVectorScorerSupplier(flatVectorsScorer.GetRandomVectorScorerSupplier(similarityFunction, vectorValues), vectorValues);
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, float[] target)
    {
        return new PrefetchableRandomVectorScorer((RandomVectorScorer.AbstractRandomVectorScorer)(flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target)));
    }

    public virtual RandomVectorScorer GetRandomVectorScorer(VectorSimilarityFunction similarityFunction, KnnVectorValues vectorValues, byte[] target)
    {
        return new PrefetchableRandomVectorScorer((RandomVectorScorer.AbstractRandomVectorScorer)(flatVectorsScorer.GetRandomVectorScorer(similarityFunction, vectorValues, target)));
    }

    public override string ToString()
    {
        return "PrefetchableFlatVectorScorer()";
    }

    /// <summary>
    /// A supplier that wraps another {@link RandomVectorScorerSupplier} to provide prefetchable
    /// scorers.
    /// </summary>
    internal class PrefetchableRandomVectorScorerSupplier : RandomVectorScorerSupplier
    {
        private readonly RandomVectorScorerSupplier randomVectorScorerSupplier;
        private readonly KnnVectorValues vectorValues;
        /// <summary>
        /// Constructs a new prefetchable scorer supplier.
        /// </summary>
        /// <param name = "randomVectorScorerSupplier">the underlying scorer supplier to delegate to</param>
        /// <param name = "vectorValues">the vector values for prefetching</param>
        public PrefetchableRandomVectorScorerSupplier(RandomVectorScorerSupplier randomVectorScorerSupplier, KnnVectorValues vectorValues)
        {
            this.randomVectorScorerSupplier = randomVectorScorerSupplier;
            this.vectorValues = vectorValues;
        }

        public virtual UpdateableRandomVectorScorer Scorer()
        {
            return new PrefetchableUpdatableRandomVectorScorer(this.randomVectorScorerSupplier.Scorer(), vectorValues);
        }

        public virtual RandomVectorScorerSupplier Copy()
        {
            return new PrefetchableRandomVectorScorerSupplier(randomVectorScorerSupplier.Copy(), vectorValues.Copy());
        }
    }

    /// <summary>
    /// A {@link RandomVectorScorer} that prefetches vector data before bulk scoring operations.
    /// 
    /// <p>This scorer delegates all operations to an underlying scorer, but intercepts {@link
    /// #bulkScore} to prefetch the required vectors before scoring.
    /// </summary>
    internal class PrefetchableRandomVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
    {
        private readonly RandomVectorScorer.AbstractRandomVectorScorer @delegate;
        /// <summary>
        /// Constructs a new prefetchable random vector scorer.
        /// </summary>
        /// <param name = "delegate">the underlying scorer to delegate to</param>
        public PrefetchableRandomVectorScorer(RandomVectorScorer.AbstractRandomVectorScorer @delegate) : base(@delegate.Values())
        {
            this.@delegate = @delegate;
        }

        public override float Score(int node)
        {
            return @delegate.Score(node);
        }

        /// <summary>
        /// Scores multiple nodes with prefetching optimization.
        /// 
        /// <p>Prefetches vector data before delegating to the underlying scorer for improved
        /// performance.
        /// </summary>
        /// <param name = "nodes">array of node ordinals to score</param>
        /// <param name = "scores">output array for computed scores</param>
        /// <param name = "numNodes">number of nodes to score</param>
        /// <returns>the maximum score computed</returns>
        /// <exception cref = "IOException">if an I/O error occurs</exception>
        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            Values().Prefetch(nodes, numNodes);
            return @delegate.BulkScore(nodes, scores, numNodes);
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

    /// <summary>
    /// An updateable random vector scorer that prefetches vector data before bulk scoring.
    /// 
    /// <p>This scorer wraps an {@link UpdateableRandomVectorScorer} and adds prefetching capability to
    /// improve performance during bulk scoring operations.
    /// </summary>
    internal class PrefetchableUpdatableRandomVectorScorer : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
    {
        private readonly UpdateableRandomVectorScorer @delegate;
        /// <summary>
        /// Constructs a new prefetchable updateable scorer.
        /// </summary>
        /// <param name = "delegate">the underlying scorer to delegate to</param>
        /// <param name = "vectorValues">the vector values for prefetching</param>
        internal PrefetchableUpdatableRandomVectorScorer(UpdateableRandomVectorScorer @delegate, KnnVectorValues vectorValues) : base(vectorValues)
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
        /// Scores multiple nodes with prefetching optimization.
        /// 
        /// <p>Prefetches vector data before performing bulk scoring.
        /// </summary>
        /// <param name = "nodes">array of node ordinals to score</param>
        /// <param name = "scores">output array for computed scores</param>
        /// <param name = "numNodes">number of nodes to score</param>
        /// <returns>the maximum score computed</returns>
        /// <exception cref = "IOException">if an I/O error occurs</exception>
        public virtual float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            Values().Prefetch(nodes, numNodes);
            return base.BulkScore(nodes, scores, numNodes);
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