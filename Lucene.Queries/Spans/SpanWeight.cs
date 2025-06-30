using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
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

namespace Lucene.Queries.Spans;
public abstract class SpanWeight : Weight
{
    /// <summary>
    /// Enumeration defining what postings information should be retrieved from the index for a given
    /// Spans
    /// </summary>
    public enum Postings
    {
        // POSITIONS {
        // 
        //     @Override
        //     public int getRequiredPostings() {
        //         return PostingsEnum.POSITIONS;
        //     }
        // }
        // 
        POSITIONS,
        // PAYLOADS {
        // 
        //     @Override
        //     public int getRequiredPostings() {
        //         return PostingsEnum.PAYLOADS;
        //     }
        // }
        // 
        PAYLOADS,
        // OFFSETS {
        // 
        //     @Override
        //     public int getRequiredPostings() {
        //         return PostingsEnum.PAYLOADS | PostingsEnum.OFFSETS;
        //     }
        // }
        // 
        OFFSETS
    // --------------------
    // TODO enum body members
    // public abstract int getRequiredPostings();
    // public Postings atLeast(Postings postings) {
    //     if (postings.compareTo(this) > 0)
    //         return postings;
    //     return this;
    // }
    // --------------------
    }

    protected readonly Similarity similarity;
    protected readonly Similarity.SimScorer simScorer;
    protected readonly string field;
    /// <summary>
    /// Create a new SpanWeight
    /// </summary>
    /// <param name = "query">the parent query</param>
    /// <param name = "searcher">the IndexSearcher to query against</param>
    /// <param name = "termStates">a map of terms to {@link TermStates} for use in building the similarity. May
    ///     be null if scores are not required</param>
    /// <exception cref = "IOException">on error</exception>
    public SpanWeight(SpanQuery query, IndexSearcher searcher, Dictionary<Term, TermStates> termStates, float boost) : base(query)
    {
        this.field = query.GetField();
        this.similarity = searcher.GetSimilarity();
        this.simScorer = BuildSimWeight(query, searcher, termStates, boost);
    }

    private Similarity.SimScorer BuildSimWeight(SpanQuery query, IndexSearcher searcher, Dictionary<Term, TermStates> termStates, float boost)
    {
        if (termStates == null || termStates.Count == 0 || query.GetField() == null)
            return null;
        TermStatistics[] termStats = new TermStatistics[termStates.Count];
        int termUpTo = 0;
        foreach (KeyValuePair<Term, TermStates> entry in termStates.EntrySet())
        {
            TermStates ts = entry.GetValue();
            if (ts.DocFreq() > 0)
            {
                termStats[termUpTo++] = searcher.TermStatistics(entry.GetKey(), ts.DocFreq(), ts.TotalTermFreq());
            }
        }

        CollectionStatistics collectionStats = searcher.CollectionStatistics(query.GetField());
        if (termUpTo > 0)
        {
            return similarity.Scorer(boost, collectionStats, ArrayUtil.CopyOfSubArray(termStats, 0, termUpTo));
        }
        else
        {
            // no terms at all exist, we won't use similarity
            return null;
        }
    }

    /// <summary>
    /// Collect all TermStates used by this Weight
    /// </summary>
    /// <param name = "contexts">a map to add the TermStates to</param>
    public abstract void ExtractTermStates(Dictionary<Term, TermStates> contexts);
    /// <summary>
    /// Expert: Return a Spans object iterating over matches from this Weight
    /// </summary>
    /// <param name = "ctx">a LeafReaderContext for this Spans</param>
    /// <returns>a Spans</returns>
    /// <exception cref = "IOException">on error</exception>
    public abstract Spans GetSpans(LeafReaderContext ctx, Postings requiredPostings);
    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        Spans spans = GetSpans(context, Postings.POSITIONS);
        if (spans == null)
        {
            return null;
        }

        LeafSimScorer docScorer = GetSimScorer(context);
        var scorer = new SpanScorer(spans, docScorer);
        return new AnonymousScorerSupplier(scorer);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override SpanScorer Get(long leadCost)
        {
            return scorer;
        }

        public override long Cost()
        {
            return scorer.GetEnumerator().Cost();
        }

        private readonly var scorer;
        public AnonymousScorerSupplier(var scorer)
        {
            this.scorer = scorer;
        }
    }

    /// <summary>
    /// Return a LeafSimScorer for this context
    /// </summary>
    /// <param name = "context">the LeafReaderContext</param>
    /// <returns>a SimWeight</returns>
    /// <exception cref = "IOException">on error</exception>
    public virtual LeafSimScorer GetSimScorer(LeafReaderContext context)
    {
        return simScorer == null ? null : new LeafSimScorer(simScorer, context.Reader(), field, true);
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        SpanScorer scorer = (SpanScorer)(Scorer(context));
        if (scorer != null)
        {
            int newDoc = scorer.GetEnumerator().Advance(doc);
            if (newDoc == doc)
            {
                if (simScorer != null)
                {
                    float freq = scorer.SloppyFreq();
                    LeafSimScorer docScorer = new LeafSimScorer(simScorer, context.Reader(), field, true);
                    Explanation freqExplanation = Explanation.Match(freq, "phraseFreq=" + freq);
                    Explanation scoreExplanation = docScorer.Explain(doc, freqExplanation);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
                }
                else
                {
                    // simScorer won't be set when scoring isn't needed
                    return Explanation.Match(0F, String.Format(Locale.ROOT, "match %s in %s without score", GetQuery(), doc));
                }
            }
        }

        return Explanation.NoMatch("no matching term");
    }

    private class TermMatch
    {
        internal Term term;
        internal int position;
        internal int startOffset;
        internal int endOffset;
    }

    public override Matches Matches(LeafReaderContext context, int doc)
    {
        return MatchesUtils.ForField(field, (() =>
        {
            Spans spans = GetSpans(context, Postings.OFFSETS);
            if (spans == null || spans.Advance(doc) != doc)
            {
                return null;
            }

            return new AnonymousMatchesIterator(spans);
        }));
    }

    private sealed class AnonymousSpanCollector : SpanCollector
    {
        public void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            innerTermCount++;
            if (innerTermCount > innerTerms.length)
            {
                TermMatch[] temp = new TermMatch[innerTermCount];
                Array.Copy(innerTerms, 0, temp, 0, innerTermCount - 1);
                innerTerms = temp;
                innerTerms[innerTermCount - 1] = new TermMatch();
            }

            innerTerms[innerTermCount - 1].term = term;
            innerTerms[innerTermCount - 1].position = position;
            innerTerms[innerTermCount - 1].startOffset = postings.StartOffset();
            innerTerms[innerTermCount - 1].endOffset = postings.EndOffset();
        }

        public void Reset()
        {
            innerTermCount = 0;
        }
    }

    private sealed class AnonymousMatchesIterator1 : MatchesIterator
    {
        internal int upto = -1;
        public bool Next()
        {
            upto++;
            return upto < innerTermCount;
        }

        public int StartPosition()
        {
            return innerTerms[upto].position;
        }

        public int EndPosition()
        {
            return innerTerms[upto].position;
        }

        public int StartOffset()
        {
            return innerTerms[upto].startOffset;
        }

        public int EndOffset()
        {
            return innerTerms[upto].endOffset;
        }

        public MatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query GetQuery()
        {
            return new TermQuery(innerTerms[upto].term);
        }
    }

    private sealed class AnonymousMatchesIterator : MatchesIterator
    {
        internal int innerTermCount = 0;
        internal TermMatch[] innerTerms = new TermMatch[0];
        internal SpanCollector termCollector = new AnonymousSpanCollector();
        public bool Next()
        {
            innerTermCount = 0;
            return spans.NextStartPosition() != Spans.NO_MORE_POSITIONS;
        }

        public int StartPosition()
        {
            return spans.StartPosition();
        }

        public int EndPosition()
        {
            return spans.EndPosition() - 1;
        }

        public int StartOffset()
        {
            if (innerTermCount == 0)
            {
                CollectInnerTerms();
            }

            return innerTerms[0].startOffset;
        }

        public int EndOffset()
        {
            if (innerTermCount == 0)
            {
                CollectInnerTerms();
            }

            return innerTerms[innerTermCount - 1].endOffset;
        }

        public MatchesIterator GetSubMatches()
        {
            if (innerTermCount == 0)
            {
                CollectInnerTerms();
            }

            return new AnonymousMatchesIterator1();
        }

        public Query GetQuery()
        {
            return this.GetQuery();
        }

        internal void CollectInnerTerms()
        {
            termCollector.Reset();
            spans.Collect(termCollector);
            DummyArrays.Sort(innerTerms, 0, innerTermCount, Comparator.Comparing(((a) => a.position)));
        }

        private readonly Spans spans;
        public AnonymousMatchesIterator(Spans spans)
        {
            this.spans = spans;
        }
    }
}