using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public abstract class QueryRescorer : Rescorer
{
    private readonly Query query;
    /// <summary>
    /// Sole constructor, passing the 2nd pass query to assign scores to the 1st pass hits.
    /// </summary>
    public QueryRescorer(Query query)
    {
        this.query = query;
    }

    /// <summary>
    /// Implement this in a subclass to combine the first pass and second pass scores. If
    /// secondPassMatches is false then the second pass query failed to match a hit from the first pass
    /// query, and you should ignore the secondPassScore.
    /// </summary>
    protected abstract float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore);
    public override TopDocs Rescore(IndexSearcher searcher, TopDocs firstPassTopDocs, int topN)
    {
        ScoreDoc[] hits = firstPassTopDocs.scoreDocs.Clone();
        Arrays.Sort(hits, new AnonymousIComparer());
        IList<LeafReaderContext> leaves = searcher.GetIndexReader().Leaves();
        Query rewritten = searcher.Rewrite(query);
        Weight weight = searcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
        // Now merge sort docIDs from hits, with reader's leaves:
        int hitUpto = 0;
        int readerUpto = -1;
        int endDoc = 0;
        int docBase = 0;
        Scorer scorer = null;
        while (hitUpto < hits.Length)
        {
            ScoreDoc hit = hits[hitUpto];
            int docID = hit.doc;
            LeafReaderContext readerContext = null;
            while (docID >= endDoc)
            {
                readerUpto++;
                readerContext = leaves[readerUpto];
                endDoc = readerContext.docBase + readerContext.Reader().MaxDoc();
            }

            if (readerContext != null)
            {
                // We advanced to another segment:
                docBase = readerContext.docBase;
                scorer = weight.Scorer(readerContext);
            }

            if (scorer != null)
            {
                int targetDoc = docID - docBase;
                int actualDoc = scorer.DocID();
                if (actualDoc < targetDoc)
                {
                    actualDoc = scorer.GetEnumerator().Advance(targetDoc);
                }

                if (actualDoc == targetDoc)
                {
                    // Query did match this doc:
                    hit.score = Combine(hit.score, true, scorer.Score());
                }
                else
                {
                    hit.score = Combine(hit.score, false, 0F);
                }
            }
            else
            {
                // Query did not match this doc:
                hit.score = Combine(hit.score, false, 0F);
            }

            hitUpto++;
        }

        IComparer<ScoreDoc> sortDocComparator = new AnonymousIComparer1();
        if (topN < hits.Length)
        {
            ArrayUtil.Select(hits, 0, hits.Length, topN, sortDocComparator);
            ScoreDoc[] subset = new ScoreDoc[topN];
            Array.Copy(hits, 0, subset, 0, topN);
            hits = subset;
        }

        Arrays.Sort(hits, sortDocComparator);
        return new TopDocs(firstPassTopDocs.totalHits, hits);
    }

    private sealed class AnonymousIComparer : IComparer<ScoreDoc>
    {
        public int Compare(ScoreDoc a, ScoreDoc b)
        {
            return a.doc - b.doc;
        }
    }

    private sealed class AnonymousIComparer1 : IComparer<ScoreDoc>
    {
        public int Compare(ScoreDoc a, ScoreDoc b)
        {
            // Sort by score descending, then docID ascending:
            if (a.score > b.score)
            {
                return -1;
            }
            else if (a.score < b.score)
            {
                return 1;
            }
            else
            {
                // because docIDs are >= 0:
                return a.doc - b.doc;
            }
        }
    }

    public override Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID)
    {
        Explanation secondPassExplanation = searcher.Explain(query, docID);
        Number secondPassScore = secondPassExplanation.IsMatch() ? secondPassExplanation.GetValue() : null;
        float score;
        if (secondPassScore == null)
        {
            score = Combine(firstPassExplanation.GetValue().FloatValue(), false, 0F);
        }
        else
        {
            score = Combine(firstPassExplanation.GetValue().FloatValue(), true, secondPassScore.FloatValue());
        }

        Explanation first = Explanation.Match(firstPassExplanation.GetValue(), "first pass score", firstPassExplanation);
        Explanation second;
        if (secondPassScore == null)
        {
            second = Explanation.NoMatch("no second pass score");
        }
        else
        {
            second = Explanation.Match(secondPassScore, "second pass score", secondPassExplanation);
        }

        return Explanation.Match(score, "combined first and second pass score using " + GetType(), first, second);
    }

    /// <summary>
    /// Sugar API, calling {#rescore} using a simple linear combination of firstPassScore + weight *
    /// secondPassScore
    /// </summary>
    public static TopDocs Rescore(IndexSearcher searcher, TopDocs topDocs, Query query, double weight, int topN)
    {
        return new AnonymousQueryRescorer(query, weight).Rescore(searcher, topDocs, topN);
    }

    private sealed class AnonymousQueryRescorer : QueryRescorer
    {
        protected override float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore)
        {
            float score = firstPassScore;
            if (secondPassMatches)
            {
                score += weight * secondPassScore;
            }

            return score;
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly double weight;
        public AnonymousQueryRescorer(Org.Apache.Lucene.Search.Query query, double weight) : base(query)
        {
            this.query = query;
            this.weight = weight;
        }
    }
}