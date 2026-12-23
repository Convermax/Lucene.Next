using Lucene.Search.Knn;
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

namespace Lucene.Search;
public class TopKnnCollector : AbstractKnnCollector
{
    protected readonly NeighborQueue queue;
    /// <summary>
    /// Constructor, with default search strategy
    /// </summary>
    public TopKnnCollector(int k, int visitLimit) : this(k, visitLimit, null)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "k">the number of neighbors to collect</param>
    /// <param name = "visitLimit">how many vector nodes the results are allowed to visit</param>
    /// <param name = "searchStrategy">the search strategy to use</param>
    public TopKnnCollector(int k, int visitLimit, KnnSearchStrategy searchStrategy) : base(k, visitLimit, searchStrategy)
    {
        this.queue = new NeighborQueue(k, false);
    }

    public override bool Collect(int docId, float similarity)
    {
        return queue.InsertWithOverflow(docId, similarity);
    }

    public override float MinCompetitiveSimilarity()
    {
        return queue.Size() >= K() ? queue.TopScore() : float.NegativeInfinity;
    }

    public override TopDocs TopDocs()
    {
        if (Asserts.Enabled && !(queue.Size() <= K()))
            throw new InvalidOperationException("Tried to collect more results than the maximum number allowed");
        ScoreDoc[] scoreDocs = new ScoreDoc[queue.Size()];
        for (int i = 1; i <= scoreDocs.Length; i++)
        {
            scoreDocs[scoreDocs.Length - i] = new ScoreDoc(queue.TopNode(), queue.TopScore());
            queue.Pop();
        }

        TotalHits.Relation relation = EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO;
        return new TopDocs(new TotalHits(VisitedCount(), relation), scoreDocs);
    }

    public override int NumCollected()
    {
        return queue.Size();
    }

    public override string ToString()
    {
        return "TopKnnCollector[k=" + K() + ", size=" + queue.Size() + "]";
    }
}
