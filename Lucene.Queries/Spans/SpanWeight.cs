using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using static Lucene.Search.Similarities.Similarity;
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
        POSITIONS,
        PAYLOADS,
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
    public SpanWeight(SpanQuery query, IndexSearcher searcher, IDictionary<Term, TermStates> termStates, float boost) : base(query)
    {
        this.field = query.GetField();
        this.similarity = searcher.GetSimilarity();
        this.simScorer = BuildSimWeight(query, searcher, termStates, boost);
    }

    private Similarity.SimScorer BuildSimWeight(SpanQuery query, IndexSearcher searcher, IDictionary<Term, TermStates> termStates, float boost)
    {
        if (termStates == null || termStates.Count == 0 || query.GetField() == null)
            return null;
        TermStats[] termStats = new TermStats[termStates.Count];
        int termUpTo = 0;
        foreach (KeyValuePair<Term, TermStates> entry in termStates.EntrySet())
        {
            TermStates ts = entry.GetValue();
            if (ts.DocFreq() > 0)
            {
                termStats[termUpTo++] = searcher.TermStats(entry.GetKey(), ts.DocFreq(), ts.TotalTermFreq());
            }
        }

        if (termUpTo > 0)
        {
            termStats = ArrayUtil.CopyOfSubArray(termStats, 0, termUpTo);
            FieldStats fieldStats = searcher.FieldStats(query.GetField());
            if (fieldStats == null)
            {
                // the query field and term fields can be different (see FieldMaskingSpanQuery);
                // if the query field has no indexed documents then the stats will be missing.
                // Use the stats of the fields the terms come from, as the query field stands in for those.
                fieldStats = FieldStatsFromTermFields(query.GetField(), searcher, termStates);
            }

            if (fieldStats == null)
            {
                // an IndexSearcher subclass can return null stats for the term fields too,
                // so calculate some stats that are roughly right from the term stats
                fieldStats = FieldStatsFromTerms(query.GetField(), searcher, termStats);
            }

            return similarity.Scorer(boost, fieldStats, termStats);
        }
        else
        {
            // no terms at all exist, we won't use similarity
            return null;
        }
    }

    private static FieldStats FieldStatsFromTermFields(string field, IndexSearcher searcher, IDictionary<Term, TermStates> termStates)
    {
        long maxDoc = 0;
        long docCount = 0;
        long sumTotalTermFreq = 0;
        long sumDocFreq = 0;
        ISet<string> termFields = new HashSet<string>();
        foreach (KeyValuePair<Term, TermStates> entry in termStates.EntrySet())
        {
            // process each field once, if it actually has docs
            FieldStats fs;
            if (entry.GetValue().DocFreq() > 0 && termFields.Add(entry.GetKey().Field()) && (fs = searcher.FieldStats(entry.GetKey().Field())) != null)
            {
                maxDoc = Math.Max(maxDoc, fs.maxDoc);
                docCount = Math.Max(docCount, fs.docCount);
                sumTotalTermFreq = Math.Max(sumTotalTermFreq, fs.sumTotalTermFreq);
                sumDocFreq = Math.Max(sumDocFreq, fs.sumDocFreq);
            }
        }

        if (docCount == 0)
        {
            return null;
        }

        return new FieldStats(field, maxDoc, docCount, sumTotalTermFreq, sumDocFreq);
    }

    private static FieldStats FieldStatsFromTerms(string field, IndexSearcher searcher, TermStats[] termStats)
    {
        long docCount = 0;
        long sumDocFreq = 0;
        long sumTotalTermFreq = 0;
        foreach (TermStats ts in termStats)
        {
            docCount = Math.Max(docCount, ts.docFreq);
            sumDocFreq += ts.docFreq;
            sumTotalTermFreq += ts.totalTermFreq;
        }

        // term stats might be overridden, so need to make sure the doc count is within the index reader
        // docs
        long maxDoc = Math.Max(searcher.GetIndexReader().MaxDoc(), docCount);
        return new FieldStats(field, maxDoc, docCount, sumTotalTermFreq, sumDocFreq);
    }

    /// <summary>
    /// Collect all TermStates used by this Weight
    /// </summary>
    /// <param name = "contexts">a map to add the TermStates to</param>
    public abstract void ExtractTermStates(IDictionary<Term, TermStates> contexts);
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

        NumericDocValues norms = context.Reader().GetNormValues(field);
        var scorer = new SpanScorer(spans, simScorer, norms);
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

        private readonly SpanScorer scorer;
        public AnonymousScorerSupplier(SpanScorer scorer)
        {
            this.scorer = scorer;
        }
    }

    /// <summary>
    /// Return the SimScorer
    /// </summary>
    public virtual Lucene.Search.Similarities.Similarity.SimScorer GetSimScorer()
    {
        return simScorer;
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
                    Explanation freqExplanation = Explanation.Match(freq, "phraseFreq=" + JavaText.Format(freq));
                    NumericDocValues norms = context.Reader().GetNormValues(field);
                    long norm = 1L;
                    if (norms != null && norms.AdvanceExact(doc))
                    {
                        norm = norms.LongValue();
                    }

                    Explanation scoreExplanation = simScorer.Explain(freqExplanation, norm);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
                }
                else
                {
                    // simScorer won't be set when scoring isn't needed
                    return Explanation.Match(0F, String.Format(Locale.ROOT, "match {0} in {1} without score", GetQuery(), doc));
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

            return new AnonymousMatchesIterator(this, spans);
        }));
    }

    private sealed class AnonymousSpanCollector : SpanCollector
    {
        private readonly AnonymousMatchesIterator pclass;

        public AnonymousSpanCollector(AnonymousMatchesIterator pclass)
        {
            this.pclass = pclass;
        }

        public void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            this.pclass.innerTermCount++;
            if (this.pclass.innerTermCount > this.pclass.innerTerms.Length)
            {
                TermMatch[] temp = new TermMatch[this.pclass.innerTermCount];
                Array.Copy(this.pclass.innerTerms, 0, temp, 0, this.pclass.innerTermCount - 1);
                this.pclass.innerTerms = temp;
                this.pclass.innerTerms[this.pclass.innerTermCount - 1] = new TermMatch();
            }

            this.pclass.innerTerms[this.pclass.innerTermCount - 1].term = term;
            this.pclass.innerTerms[this.pclass.innerTermCount - 1].position = position;
            this.pclass.innerTerms[this.pclass.innerTermCount - 1].startOffset = postings.StartOffset();
            this.pclass.innerTerms[this.pclass.innerTermCount - 1].endOffset = postings.EndOffset();
        }

        public void Reset()
        {
            this.pclass.innerTermCount = 0;
        }
    }

    private sealed class AnonymousMatchesIterator1 : MatchesIterator
    {
        internal int upto = -1;
        private AnonymousMatchesIterator aclass;

        public AnonymousMatchesIterator1(AnonymousMatchesIterator aclass)
        {
            this.aclass = aclass;
        }

        public bool Next()
        {
            upto++;
            return upto < this.aclass.innerTermCount;
        }

        public int StartPosition()
        {
            return this.aclass.innerTerms[upto].position;
        }

        public int EndPosition()
        {
            return this.aclass.innerTerms[upto].position;
        }

        public int StartOffset()
        {
            return this.aclass.innerTerms[upto].startOffset;
        }

        public int EndOffset()
        {
            return this.aclass.innerTerms[upto].endOffset;
        }

        public MatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query GetQuery()
        {
            return new TermQuery(this.aclass.innerTerms[upto].term);
        }
    }

    private sealed class AnonymousMatchesIterator : MatchesIterator
    {
        internal int innerTermCount = 0;
        internal TermMatch[] innerTerms = new TermMatch[0];
        internal SpanCollector termCollector;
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

            return new AnonymousMatchesIterator1(this);
        }

        public Query GetQuery()
        {
            return this.pclass.GetQuery();
        }

        internal void CollectInnerTerms()
        {
            termCollector.Reset();
            spans.Collect(termCollector);
            DummyArrays.Sort(innerTerms, 0, innerTermCount, Comparator.ComparingInt<TermMatch>(((a) => a.position)));
        }

        private readonly Spans spans;
        private readonly SpanWeight pclass;
        public AnonymousMatchesIterator(SpanWeight pclass, Spans spans)
        {
            this.pclass = pclass;
            this.spans = spans;
            termCollector = new AnonymousSpanCollector(this);
        }
    }
}

public static class PostingsUtils
{
    public static short GetRequiredPostings(this SpanWeight.Postings postings)
    {
        switch (postings)
        {
            case SpanWeight.Postings.POSITIONS:
                return PostingsEnum.POSITIONS;
            case SpanWeight.Postings.PAYLOADS:
                return PostingsEnum.PAYLOADS;
            case SpanWeight.Postings.OFFSETS:
                return (short)(PostingsEnum.PAYLOADS | PostingsEnum.OFFSETS);
            default:
                throw new NotImplementedException();
        }
    }
    public static SpanWeight.Postings AtLeast(this SpanWeight.Postings t, SpanWeight.Postings postings)
    {
        if (postings.CompareTo(t) > 0)
            return postings;
        return t;
    }
}