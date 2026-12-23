using static Lucene.Search.AbstractVectorSimilarityQuery;
using Lucene.Search.Knn;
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
internal class VectorSimilarityCollector : AbstractKnnCollector
{
    private readonly float resultSimilarity, decay;
    private readonly IList<ScoreDoc> scoreDocList;
    private float minCompetitiveSimilarity;
    /// <summary>
    /// Perform a similarity-based graph search, using the default {@link KnnSearchStrategy} of
    /// {@linkplain AbstractVectorSimilarityQuery#DEFAULT_STRATEGY similarity-threshold queries}.
    /// </summary>
    /// <param name = "resultSimilarity">similarity score for result collection.</param>
    /// <param name = "decay">decay factor for graph traversal buffer.</param>
    /// <param name = "visitLimit">limit on number of nodes to visit.</param>
    public VectorSimilarityCollector(float resultSimilarity, float decay, long visitLimit) : this(resultSimilarity, decay, visitLimit, AbstractVectorSimilarityQuery.DEFAULT_STRATEGY)
    {
    }

    /// <summary>
    /// Perform a similarity-based graph search, using a caller-supplied {@link KnnSearchStrategy}.
    /// </summary>
    /// <param name = "resultSimilarity">similarity score for result collection.</param>
    /// <param name = "decay">decay factor for graph traversal buffer.</param>
    /// <param name = "visitLimit">limit on number of nodes to visit.</param>
    /// <param name = "searchStrategy">the {@link KnnSearchStrategy} to use during graph search. If {@code
    ///     null}, the {@linkplain AbstractVectorSimilarityQuery#DEFAULT_STRATEGY default strategy} is
    ///     used.</param>
    public VectorSimilarityCollector(float resultSimilarity, float decay, long visitLimit, KnnSearchStrategy searchStrategy) : base(1, visitLimit, searchStrategy == null ? AbstractVectorSimilarityQuery.DEFAULT_STRATEGY : searchStrategy)
    {
        if (Asserts.Enabled && !(float.IsNaN(resultSimilarity) == false))
            throw new InvalidOperationException("resultSimilarity must have a valid value; got " + resultSimilarity);
        if (Asserts.Enabled && !(float.IsNaN(decay) == false))
            throw new InvalidOperationException("decay must have a valid value; got " + decay);
        if (Asserts.Enabled && !(decay >= DECAY_MAX_APPROXIMATION && decay <= DECAY_MAX_QUALITY))
            throw new InvalidOperationException("decay must lie in range [DECAY_MAX_APPROXIMATION = 0, DECAY_MAX_QUALITY = 1]; got " + decay);
        this.resultSimilarity = resultSimilarity;
        this.decay = decay;
        this.scoreDocList = new List<ScoreDoc>();
        this.minCompetitiveSimilarity = MathUtils.NextUp(float.NegativeInfinity);
    }

    public override bool Collect(int docId, float similarity)
    {
        // Returns true / false based on whether minCompetitiveSimilarity has been updated
        if (similarity >= resultSimilarity)
        {
            scoreDocList.Add(new ScoreDoc(docId, similarity));
        }
        else if (decay < DECAY_MAX_QUALITY)
        {
            // decay buffer towards score of current node
            minCompetitiveSimilarity = (float)((similarity + ((double)(minCompetitiveSimilarity) - similarity) * decay));
            return true;
        }

        return false;
    }

    public override float MinCompetitiveSimilarity()
    {
        return minCompetitiveSimilarity;
    }

    public override TopDocs TopDocs()
    {
        // Results are not returned in a sorted order to prevent unnecessary calculations (because we do
        // not need to maintain the topK)
        TotalHits.Relation relation = EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO;
        return new TopDocs(new TotalHits(VisitedCount(), relation), scoreDocList.ToArray());
    }

    public override int NumCollected()
    {
        return scoreDocList.Count;
    }
}