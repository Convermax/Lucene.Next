using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
using static Lucene.Search.Knn.KnnSearchStrategy;
using Lucene.Util;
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

namespace Lucene.Search;
public abstract class FloatVectorSimilarityQuery : AbstractVectorSimilarityQuery
{
    private readonly float[] target;

    /// <summary>
    /// A {@link FloatVectorSimilarityQuery} with an adaptive threshold for graph traversal.
    /// </summary>
    public class Adaptive : FloatVectorSimilarityQuery
    {
        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// VectorSimilarityCollector}, with a caller-supplied {@link KnnSearchStrategy}. If a filter is
        /// applied, it traverses as many nodes as the cost of the filter, and then falls back to exact
        /// search if results are incomplete.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "resultSimilarity">similarity score for result collection.</param>
        /// <param name = "decay">decay factor for graph traversal buffer.</param>
        /// <param name = "filter">a filter applied before the vector search.</param>
        /// <param name = "searchStrategy">the {@link KnnSearchStrategy} to use during graph search. If {@code
        ///     null}, this query's own default is used: an {@link Hnsw} with {@code
        ///     filteredSearchThreshold == 0}, which preserves this query's filter handling. Note this
    ///     differs from {@link Hnsw#DEFAULT}, which uses a threshold of 60. The underlying format
    /// may     not support all strategies and is free to ignore the requested strategy.</param>
        public Adaptive(string field, float[] target, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy) : base(field, target, resultSimilarity, decay, filter, searchStrategy)
        {
        }

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// VectorSimilarityCollector}, with the default {@link KnnSearchStrategy}. If a filter is
        /// applied, it traverses as many nodes as the cost of the filter, and then falls back to exact
        /// search if results are incomplete.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "resultSimilarity">similarity score for result collection.</param>
        /// <param name = "decay">decay factor for graph traversal buffer.</param>
        /// <param name = "filter">a filter applied before the vector search.</param>
        public Adaptive(string field, float[] target, float resultSimilarity, float decay, Query filter) : this(field, target, resultSimilarity, decay, filter, DEFAULT_STRATEGY)
        {
        }

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// VectorSimilarityCollector}. If a filter is applied, it traverses as many nodes as the cost of
        /// the filter, and then falls back to exact search if results are incomplete.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "resultSimilarity">similarity score for result collection.</param>
        /// <param name = "filter">a filter applied before the vector search.</param>
        public Adaptive(string field, float[] target, float resultSimilarity, Query filter) : this(field, target, resultSimilarity, DEFAULT_DECAY, filter)
        {
        }

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// VectorSimilarityCollector}.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "resultSimilarity">similarity score for result collection.</param>
        public Adaptive(string field, float[] target, float resultSimilarity) : this(field, target, resultSimilarity, null)
        {
        }

        public override string ToString(string field)
        {
            return String.Format(Locale.ROOT, "FloatVectorSimilarityQuery.Adaptive[field={0} target=[{1:F6}...] resultSimilarity={2:F6} decay={3:F6} filter={4}]", field, base.target[0], resultSimilarity, decay, filter);
        }
    }

    /// <summary>
    /// A {@link FloatVectorSimilarityQuery} with an explicit threshold for graph traversal.
    /// </summary>
    /// <remarks>@deprecated Equivalent to the {@link FloatVectorSimilarityQuery} constructors in Lucene 10.4
    /// and earlier, use {@link Adaptive} for a more performant version.</remarks>
    [Obsolete]
    public class Explicit : FloatVectorSimilarityQuery
    {
        private float traversalSimilarity;

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// ExplicitVectorSimilarityCollector}. If a filter is applied, it traverses as many nodes as the
        /// cost of the filter, and then falls back to exact search if results are incomplete.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "traversalSimilarity">(lower) similarity score for graph traversal.</param>
        /// <param name = "resultSimilarity">(higher) similarity score for result collection.</param>
        /// <param name = "filter">a filter applied before the vector search.</param>
        public Explicit(string field, float[] target, float traversalSimilarity, float resultSimilarity, Query filter) : base(field, target, resultSimilarity, 0F, filter, DEFAULT_STRATEGY)
        {
            if (traversalSimilarity > resultSimilarity)
            {
                throw new ArgumentException("traversalSimilarity should be <= resultSimilarity");
            }

            this.traversalSimilarity = traversalSimilarity;
        }

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// ExplicitVectorSimilarityCollector}.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "traversalSimilarity">(lower) similarity score for graph traversal.</param>
        /// <param name = "resultSimilarity">(higher) similarity score for result collection.</param>
        public Explicit(string field, float[] target, float traversalSimilarity, float resultSimilarity) : this(field, target, traversalSimilarity, resultSimilarity, null)
        {
        }

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// ExplicitVectorSimilarityCollector}. If a filter is applied, it traverses as many nodes as the
        /// cost of the filter, and then falls back to exact search if results are incomplete.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "resultSimilarity">similarity score for result collection.</param>
        /// <param name = "filter">a filter applied before the vector search.</param>
        public Explicit(string field, float[] target, float resultSimilarity, Query filter) : this(field, target, resultSimilarity, resultSimilarity, filter)
        {
        }

        /// <summary>
        /// Search for all (approximate) float vectors above a similarity threshold using {@link
        /// ExplicitVectorSimilarityCollector}.
        /// </summary>
        /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
        /// <param name = "target">the target of the search.</param>
        /// <param name = "resultSimilarity">similarity score for result collection.</param>
        public Explicit(string field, float[] target, float resultSimilarity) : this(field, target, resultSimilarity, resultSimilarity, null)
        {
        }

        protected internal override KnnCollectorManager GetKnnCollectorManager()
        {
            return KnnCollectorManager.Create((visitedLimit, _, _) => new ExplicitVectorSimilarityCollector(traversalSimilarity, resultSimilarity, visitedLimit));
        }

        public override string ToString(string field)
        {
            return String.Format(Locale.ROOT, "FloatVectorSimilarityQuery.Explicit[field={0} target=[{1:F6}...] traversalSimilarity={2:F6} resultSimilarity={3:F6} filter={4}]", field, base.target[0], traversalSimilarity, resultSimilarity, filter);
        }

        public override bool Equals(Query o)
        {
            return base.Equals(o) && FloatUtils.Compare(traversalSimilarity, ((Explicit)o).traversalSimilarity) == 0;
        }

        public override int GetHashCode()
        {
            int result = base.GetHashCode();
            result = 31 * result + FloatUtils.FloatToIntBits(traversalSimilarity);
            return result;
        }
    }

    private FloatVectorSimilarityQuery(string field, float[] target, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy) : base(field, resultSimilarity, decay, filter, searchStrategy)
    {
        this.target = VectorUtil.CheckFinite(Objects.RequireNonNull(target, "target"));
    }

    internal override VectorScorer CreateVectorScorer(LeafReaderContext context)
    {
        FloatVectorValues vectorValues = context.Reader().GetFloatVectorValues(field);
        if (vectorValues == null)
        {
            return null;
        }

        return vectorValues.Scorer(target);
    }

    protected override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitLimit, KnnCollectorManager knnCollectorManager)
    {
        KnnCollector collector = knnCollectorManager.NewCollector(visitLimit, null, context);
        context.Reader().SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && base.Equals(o) && DummyArrays.Equals(target, ((FloatVectorSimilarityQuery)(o)).target);
    }

    public override int GetHashCode()
    {
        int result = base.GetHashCode();
        result = 31 * result + DummyArrays.GetHashCode(target);
        return result;
    }
}