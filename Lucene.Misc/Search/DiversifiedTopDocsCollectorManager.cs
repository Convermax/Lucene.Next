using Lucene.Internal.Hppc;
using static Lucene.Misc.Search.DiversifiedTopDocsCollector;
using Lucene.Search;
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

namespace Lucene.Misc.Search;
public abstract class DiversifiedTopDocsCollectorManager<C> : CollectorManager<C, TopDocs>
{
    private readonly int numHits;
    private readonly int maxHitsPerKey;
    /// <summary>
    /// </summary>
    /// <param name = "numHits">maximum number of results to return</param>
    /// <param name = "maxHitsPerKey">maximum number of results per key allowed in the final results</param>
    protected DiversifiedTopDocsCollectorManager(int numHits, int maxHitsPerKey)
    {
        this.numHits = numHits;
        this.maxHitsPerKey = maxHitsPerKey;
    }

    /// <summary>
    /// Merges per-slice results into a single {@link TopDocs} while re-applying the diversity
    /// constraint globally. Each per-slice collector may contain up to {@code numHits} results, but
    /// the same key can appear in multiple slices; {@code reduce} enforces {@code maxHitsPerKey}
    /// across all slices.
    /// </summary>
    public virtual TopDocs Reduce(Collection<C> collectors)
    {
        long totalHits = 0;
        IList<ScoreDocKey> allDocs = new List();
        foreach (C collector in collectors)
        {
            TopDocs topDocs = collector.TopDocs();
            totalHits += topDocs.totalHits.Value();
            foreach (ScoreDoc sd in topDocs.scoreDocs)
            {
                allDocs.Add((ScoreDocKey)(sd));
            }
        }

        // Sort descending by score; break ties ascending by doc for determinism
        allDocs.Sort(((a, b) =>
        {
            int cmp = Float.Compare(b.score, a.score);
            return cmp != 0 ? cmp : Integer.Compare(a.doc, b.doc);
        }));
        // Greedy pick: take up to numHits while honouring maxHitsPerKey per key
        LongIntHashMap keyCounts = new LongIntHashMap();
        IList<ScoreDoc> result = new List();
        foreach (ScoreDocKey sdk in allDocs)
        {
            if (!(sdk.key != null))
                Debug.Fail("sdk.key!=null");
            int count = keyCounts.GetOrDefault(sdk.key, 0);
            if (count < maxHitsPerKey)
            {
                result.Add(sdk);
                keyCounts.Put(sdk.key, count + 1);
                if (result.Count == numHits)
                {
                    break;
                }
            }
        }

        return new TopDocs(new TotalHits(totalHits, TotalHits.Relation.EQUAL_TO), result.ToArray<ScoreDoc[]>());
    }

    public abstract C NewCollector();
}