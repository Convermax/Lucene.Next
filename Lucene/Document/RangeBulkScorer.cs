using Lucene.Search;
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

namespace Lucene.Document;
internal sealed class RangeBulkScorer : BulkScorer
{
    private readonly int minDocID;
    private readonly int maxDocID;
    private readonly Scorable scorer;
    private readonly DocIdSetIterator iterator;
    /// <summary>
    /// Creates a bulk scorer that collects only within {@code [minDocID, maxDocID)}.
    /// </summary>
    public RangeBulkScorer(DocIdSetIterator iterator, float score, int minDocID, int maxDocID)
    {
        if (minDocID >= maxDocID)
        {
            throw new ArgumentException("minDocID must be less than maxDocID");
        }

        this.minDocID = minDocID;
        this.maxDocID = maxDocID;
        this.iterator = Objects.RequireNonNull(iterator);
        this.scorer = new AnonymousScorable(score);
    }

    private sealed class AnonymousScorable : Scorable
    {
        public override float Score()
        {
            return score;
        }

        private readonly float score;
        public AnonymousScorable(float score)
        {
            this.score = score;
        }
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorer);
        DocIdSetIterator competitiveIterator = collector.CompetitiveIterator();
        if (competitiveIterator != null)
        {
            if (competitiveIterator.DocID() > min)
            {
                min = competitiveIterator.DocID();
                // The competitive iterator may not match any docs in the range.
                min = Math.Min(min, max);
            }
        }

        if (max <= minDocID)
        {
            iterator.Advance(minDocID);
        }
        else if (min >= maxDocID)
        {
            iterator.Advance(maxDocID);
        }
        else
        {
            int filteredMin = Math.Max(min, minDocID);
            int filteredMax = Math.Min(max, maxDocID);
            iterator.Advance(filteredMin);
            if (acceptDocs == null)
            {
                if (filteredMin < filteredMax)
                {
                    collector.CollectRange(filteredMin, filteredMax);
                }
            }
            else
            {
                int rangeStart = -1;
                for (int doc = filteredMin; doc < filteredMax; doc++)
                {
                    if (acceptDocs[doc])
                    {
                        if (rangeStart < 0)
                        {
                            rangeStart = doc;
                        }
                    }
                    else if (rangeStart >= 0)
                    {
                        collector.CollectRange(rangeStart, doc);
                        rangeStart = -1;
                    }
                }

                if (rangeStart >= 0)
                {
                    collector.CollectRange(rangeStart, filteredMax);
                }
            }

            iterator.Advance(filteredMax);
        }

        return iterator.DocID();
    }

    public override long Cost()
    {
        return maxDocID - minDocID;
    }
}