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

namespace Org.Apache.Lucene.Search;
internal class VectorSimilarityCollector : AbstractKnnCollector
{
    private readonly float traversalSimilarity, resultSimilarity;
    private float maxSimilarity;
    private readonly IList<ScoreDoc> scoreDocList;
    /// <summary>
    /// Perform a similarity-based graph search. The graph is traversed till better scoring nodes are
    /// available, or the best candidate is below {@link #traversalSimilarity}. All traversed nodes
    /// above {@link #resultSimilarity} are collected.
    /// </summary>
    /// <param name = "traversalSimilarity">(lower) similarity score for graph traversal.</param>
    /// <param name = "resultSimilarity">(higher) similarity score for result collection.</param>
    /// <param name = "visitLimit">limit on number of nodes to visit.</param>
    public VectorSimilarityCollector(float traversalSimilarity, float resultSimilarity, long visitLimit) : base(1, visitLimit)
    {
        if (traversalSimilarity > resultSimilarity)
        {
            throw new ArgumentException("traversalSimilarity should be <= resultSimilarity");
        }

        this.traversalSimilarity = traversalSimilarity;
        this.resultSimilarity = resultSimilarity;
        this.maxSimilarity = Float.NEGATIVE_INFINITY;
        this.scoreDocList = new List();
    }

    public override bool Collect(int docId, float similarity)
    {
        maxSimilarity = Math.Max(maxSimilarity, similarity);
        if (similarity >= resultSimilarity)
        {
            scoreDocList.Add(new ScoreDoc(docId, similarity));
        }

        return true;
    }

    public override float MinCompetitiveSimilarity()
    {
        return Math.Min(traversalSimilarity, maxSimilarity);
    }

    public override TopDocs TopDocs()
    {
        // Results are not returned in a sorted order to prevent unnecessary calculations (because we do
        // not need to maintain the topK)
        TotalHits.Relation relation = EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO;
        return new TopDocs(new TotalHits(VisitedCount(), relation), scoreDocList.ToArray<ScoreDoc[]>());
    }

    public override int NumCollected()
    {
        return scoreDocList.Count;
    }
}