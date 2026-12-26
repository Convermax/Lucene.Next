using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search.Highlight;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Helps the <see cref="FieldOffsetStrategy"/> with position sensitive queries (e.g. highlight phrases
/// correctly). This is a stateful class holding information about the query, but it can (and is)
/// re-used across highlighting documents. Despite this state, it's immutable after construction.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
// TODO rename to SpanHighlighting ?
public class PhraseHelper
{
    public static readonly PhraseHelper None = new PhraseHelper(MatchAllDocsQuery.Instance, "_ignored_", _ => false, _ => null, _ => null, true);

    private readonly string fieldName;
    private readonly HashSet<BytesRef> positionInsensitiveTerms; // (TermQuery terms)
    private readonly HashSet<SpanQuery> spanQueries;
    private readonly bool willRewrite;
    private readonly Predicate<string> fieldMatcher;

    /// <summary>
    /// Constructor. <c>rewriteQueryPred</c> is an extension hook to override the default choice of
    /// <see cref="WeightedSpanTermExtractor.MustRewriteQuery(SpanQuery)"/>. By default unknown query types
    /// are rewritten, so use this to return <c>false</c> if you know the query doesn't need
    /// to be rewritten. Similarly, <c>preExtractRewriteFunction</c> is also an extension hook for
    /// extract to allow different queries to be set before the <see cref="WeightedSpanTermExtractor"/>'s
    /// extraction is invoked. <c>ignoreQueriesNeedingRewrite</c> effectively ignores any query clause
    /// that needs to be "rewritten", which is usually limited to just a <c>SpanMultiTermQueryWrapper</c> but could be other custom ones. <c>fieldMatcher</c> The field name
    /// predicate to use for extracting the query part that must be highlighted.
    /// </summary>
    public PhraseHelper(Query query, string field, Predicate<string> fieldMatcher, Func<SpanQuery, bool?> rewriteQueryPred, Func<Query, ICollection<Query>> preExtractRewriteFunction, bool ignoreQueriesNeedingRewrite)
    {
        this.fieldName = field;
        this.fieldMatcher = fieldMatcher;
        // filter terms to those we want
        positionInsensitiveTerms = new HashSet<BytesRef>();
        spanQueries = new HashSet<SpanQuery>();

        // TODO Have toSpanQuery(query) Function as an extension point for those with custom Query impls

        // boolean wrapped in 1-ary array so it's mutable from inner class
        bool[] mustRewriteHolder = new bool[] { false };

        // For TermQueries or other position insensitive queries, collect the Terms.
        // For other Query types, WSTE will convert to an equivalent SpanQuery.  NOT extracting position
        // spans here.
        new AnonymousWeightedSpanTermExtractor(this, query, rewriteQueryPred, preExtractRewriteFunction, ignoreQueriesNeedingRewrite, mustRewriteHolder); // calling the constructor triggered the extraction/visiting we want.  Hacky; yes.

        willRewrite = mustRewriteHolder[0];
    }

    private sealed class AnonymousWeightedSpanTermExtractor : WeightedSpanTermExtractor
    {
        private readonly PhraseHelper pclass;
        private readonly Func<SpanQuery, bool?> rewriteQueryPred;
        private readonly Func<Query, ICollection<Query>> preExtractRewriteFunction;
        private readonly bool ignoreQueriesNeedingRewrite;
        private readonly bool[] mustRewriteHolder;

        public AnonymousWeightedSpanTermExtractor(PhraseHelper pclass, Query query, Func<SpanQuery, bool?> rewriteQueryPred, Func<Query, ICollection<Query>> preExtractRewriteFunction, bool ignoreQueriesNeedingRewrite, bool[] mustRewriteHolder) : base(pclass.fieldName)
        {
            this.pclass = pclass;
            this.rewriteQueryPred = rewriteQueryPred;
            this.preExtractRewriteFunction = preExtractRewriteFunction;
            this.ignoreQueriesNeedingRewrite = ignoreQueriesNeedingRewrite;
            this.mustRewriteHolder = mustRewriteHolder;

            ExpandMultiTermQuery = true; // necessary for mustRewriteQuery(spanQuery) to work.

            try
            {
                // null because we won't actually extract right now; we're not collecting
                Extract(query, 1F, null);
            }
            catch (Exception e)
            {
                throw new Exception(e.Message, e);
            }
        }

        protected override void Extract(Query query, float boost, IDictionary<string, WeightedSpanTerm> terms)
        {
            ICollection<Query> newQueriesToExtract = preExtractRewriteFunction(query);
            if (newQueriesToExtract != null)
            {
                foreach (Query newQuery in newQueriesToExtract)
                {
                    Extract(newQuery, boost, terms);
                }
            }
            else
            {
                base.Extract(query, boost, terms);
            }
        }

        protected override bool IsQueryUnsupported(Type clazz)
        {
            if (clazz.IsAssignableFrom(typeof(MultiTermQuery)))
            {
                return true; // We do MTQ processing separately in MultiTermHighlighting.java
            }

            return true; // TODO set to false and provide a hook to customize certain queries.
        }

        // called on Query types that are NOT position sensitive, e.g. TermQuery
        protected override void ExtractWeightedTerms(IDictionary<string, WeightedSpanTerm> terms, Query query, float boost)
        {
            query.Visit(new AnonymousQueryVisitor(pclass));
        }

        private sealed class AnonymousQueryVisitor(PhraseHelper pclass) : QueryVisitor
        {
            public override bool AcceptField(string field)
            {
                return pclass.fieldMatcher(field);
            }

            public override void ConsumeTerms(Query query, params Term[] terms)
            {
                foreach (Term term in terms)
                {
                    pclass.positionInsensitiveTerms.Add(term.Bytes);
                }
            }
        }

        // called on SpanQueries. Some other position-sensitive queries like PhraseQuery are converted
        // beforehand
        protected override void ExtractWeightedSpanTerms(IDictionary<string, WeightedSpanTerm> terms, SpanQuery spanQuery, float boost)
        {
            // if this span query isn't for this field, skip it.
            HashSet<string> fieldNameSet = new HashSet<string>(); // TODO reuse.  note: almost always size 1
            CollectSpanQueryFields(spanQuery, fieldNameSet);
            foreach (string spanField in fieldNameSet)
            {
                if (!pclass.fieldMatcher(spanField))
                {
                    return;
                }
            }

            bool mustRewriteQuery = MustRewriteQuery(spanQuery);
            if (ignoreQueriesNeedingRewrite && mustRewriteQuery)
            {
                return; // ignore this query
            }

            mustRewriteHolder[0] |= mustRewriteQuery;

            pclass.spanQueries.Add(spanQuery);
        }

        protected override bool MustRewriteQuery(SpanQuery spanQuery)
        {
            bool? rewriteQ = rewriteQueryPred(spanQuery); // allow to override
            return rewriteQ.HasValue ? rewriteQ.Value : base.MustRewriteQuery(spanQuery);
        }
    }

    public virtual HashSet<SpanQuery> SpanQueries => spanQueries;

    /// <summary>
    /// If there is no position sensitivity then use of the instance of this class can be ignored.
    /// </summary>
    public virtual bool HasPositionSensitivity()
    {
        return spanQueries.IsEmpty() == false;
    }

    /// <summary>
    /// Rewrite is needed for handling a <c>SpanMultiTermQueryWrapper</c> (MTQ / wildcards) or some
    /// custom things. When true, the resulting term list will probably be different than what it was
    /// known to be initially.
    /// </summary>
    public virtual bool WillRewrite()
    {
        return willRewrite;
    }

    /// <summary>
    /// Returns the terms that are position-insensitive (sorted).
    /// </summary>
    public virtual BytesRef[] AllPositionInsensitiveTerms
    {
        get
        {
            BytesRef[] result = positionInsensitiveTerms.ToArray();
            Arrays.Sort(result);
            return result;
        }
    }

    /// <summary>
    /// Given the internal SpanQueries, produce a number of OffsetsEnum into the <c>results</c> param.
    /// </summary>
    public virtual void CreateOffsetsEnumsForSpans(LeafReader leafReader, int docId, IList<OffsetsEnum> results)
    {
        leafReader = new SingleFieldWithOffsetsFilterLeafReader(leafReader, fieldName);
        // TODO avoid searcher and do what it does to rewrite & get weight?
        IndexSearcher searcher = new IndexSearcher(leafReader);
        searcher.QueryCache = null;

        // for each SpanQuery, grab its Spans and put it into a PriorityQueue
        PriorityQueue<Spans> spansPriorityQueue = PriorityQueue<Spans>.UsingComparator(spanQueries.Count, Comparer<Spans>.Create((a, b) => a.StartPosition.CompareTo(b.StartPosition)));
        foreach (Query query in spanQueries)
        {
            Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.CompleteNoScores, 1);
            Scorer scorer = weight.GetScorer(leafReader.Context);
            if (scorer == null)
            {
                continue;
            }

            TwoPhaseIterator twoPhaseIterator = scorer.GetTwoPhaseIterator();
            if (twoPhaseIterator != null)
            {
                if (twoPhaseIterator.Approximation.Advance(docId) != docId || !twoPhaseIterator.Matches())
                {
                    continue;
                }
            }
            else if (scorer.GetIterator().Advance(docId) != docId)
            { // preposition, and return doing nothing if find none
                continue;
            }

            Spans spans = ((SpanScorer)scorer).Spans;
            if (Asserts.Enabled && !(spans.DocID == docId))
                throw new InvalidOperationException("spans.DocID==docId");
            if (spans.NextStartPosition() != Spans.NoMorePositions)
            {
                spansPriorityQueue.Add(spans);
            }
        }

        // Iterate the Spans in the PriorityQueue, collecting as we go.  By using a PriorityQueue
        // ordered by position,
        //   the underlying offsets in our collector will be mostly appended to the end of arrays
        // (efficient).
        // note: alternatively it'd interesting if we produced one OffsetsEnum that internally advanced
        //   this PriorityQueue when nextPosition is called; it would cap what we have to cache for
        // large docs and
        //   exiting early (due to maxLen) is easy.
        //   But at least we have an accurate "freq" and it shouldn't be too much data to collect.  Even
        // SpanScorer
        //   navigates the spans fully to compute a good freq (and thus score)!
        OffsetSpanCollector spanCollector = new OffsetSpanCollector(this);
        while (spansPriorityQueue.Count > 0)
        {
            Spans spans = spansPriorityQueue.Top;
            // TODO limit to a capped endOffset length somehow so we can break this loop early
            spans.Collect(spanCollector);

            if (spans.NextStartPosition() == Spans.NoMorePositions)
            {
                spansPriorityQueue.Pop();
            }
            else
            {
                spansPriorityQueue.UpdateTop();
            }
        }

        results.AddAll(spanCollector.termToOffsetsEnums.Values());
    }

    /// <summary>
    /// Needed to support the ability to highlight a query irrespective of the field a query refers to
    /// (aka requireFieldMatch=false). This reader will just delegate every call to a single field in
    /// the wrapped LeafReader. This way we ensure that all queries going through this reader target
    /// the same field.
    /// </summary>
    private sealed class SingleFieldWithOffsetsFilterLeafReader : FilterLeafReader
    {
        internal readonly string fieldName;

        internal SingleFieldWithOffsetsFilterLeafReader(LeafReader @in, string fieldName) : base(@in)
        {
            this.fieldName = fieldName;
        }

        public override FieldInfos FieldInfos
        {
            get
            {
                throw new NotSupportedException(); // TODO merge them
            }
        }

        public override Terms GetTerms(string field)
        {
            // ensure the underlying PostingsEnum returns offsets.  It's sad we have to do this to use the
            // SpanCollector.
            return new AnonymousFilterTerms(@in.GetTerms(fieldName));
        }

        private sealed class AnonymousFilterTerms(Terms terms) : FilterTerms(terms)
        {
            public override TermsEnum GetIterator()
            {
                return new AnonymousFilterTermsEnum(@in.GetIterator());
            }

            private sealed class AnonymousFilterTermsEnum(TermsEnum termsEnum) : FilterTermsEnum(termsEnum)
            {
                public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
                {
                    return base.GetPostings(reuse, flags | PostingsEnum.Offsets);
                }
            }
        }

        public override NumericDocValues GetNormValues(string field)
        {
            return base.GetNormValues(fieldName);
        }

        public override ICacheHelper CoreCacheHelper => null;

        public override ICacheHelper ReaderCacheHelper => null;
    }

    private class OffsetSpanCollector(PhraseHelper pclass) : ISpanCollector
    {
        internal Dictionary<BytesRef, SpanCollectedOffsetsEnum> termToOffsetsEnums = new Dictionary<BytesRef, SpanCollectedOffsetsEnum>();

        public virtual void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            if (!pclass.fieldMatcher(term.Field))
            {
                return;
            }

            SpanCollectedOffsetsEnum offsetsEnum = termToOffsetsEnums.GetValueOrDefault(term.Bytes);
            if (offsetsEnum == null)
            {
                // If it's pos insensitive we handle it outside of PhraseHelper.  term.field() is from the
                // Query.
                if (pclass.positionInsensitiveTerms.Contains(term.Bytes))
                {
                    return;
                }

                offsetsEnum = new SpanCollectedOffsetsEnum(term.Bytes, postings.Freq);
                termToOffsetsEnums.Put(term.Bytes, offsetsEnum);
            }

            offsetsEnum.Add(postings.StartOffset, postings.EndOffset);
        }

        public virtual void Reset()
        { // called when at a new position.  We don't care.
        }
    }

    private class SpanCollectedOffsetsEnum : OffsetsEnum
    {
        // TODO perhaps optionally collect (and expose) payloads?
        private readonly BytesRef term;
        private readonly int[] startOffsets;
        private readonly int[] endOffsets;
        private int numPairs = 0;
        private int enumIdx = -1;

        internal SpanCollectedOffsetsEnum(BytesRef term, int postingsFreq)
        {
            this.term = term;
            // hopefully not wasteful?  At least we needn't resize it.
            this.startOffsets = new int[postingsFreq];
            this.endOffsets = new int[postingsFreq];
        }

        // called from collector before it's navigated
        internal virtual void Add(int startOffset, int endOffset)
        {
            if (Asserts.Enabled && !(enumIdx == -1))
                throw new InvalidOperationException("bad state");

            // loop backwards since we expect a match at the end or close to it.  We expect O(1) not O(N).
            int pairIdx = numPairs - 1;
            for (; pairIdx >= 0; pairIdx--)
            {
                int iStartOffset = startOffsets[pairIdx];
                int iEndOffset = endOffsets[pairIdx];
                int cmp = iStartOffset.CompareTo(startOffset);
                if (cmp == 0)
                {
                    cmp = iEndOffset.CompareTo(endOffset);
                }

                if (cmp == 0)
                {
                    return; // we already have this offset-pair for this term
                }
                else if (cmp < 0)
                {
                    break; // we will insert offsetPair to the right of pairIdx
                }
            }
            // pairIdx is now one position to the left of where we insert the new pair
            // shift right any pairs by one to make room
            int shiftLen = numPairs - (pairIdx + 1);
            if (shiftLen > 0)
            {
                Array.Copy(startOffsets, pairIdx + 1, startOffsets, pairIdx + 2, shiftLen);
                Array.Copy(endOffsets, pairIdx + 1, endOffsets, pairIdx + 2, shiftLen);
            }
            // now we can place the offset pair
            startOffsets[pairIdx + 1] = startOffset;
            endOffsets[pairIdx + 1] = endOffset;
            numPairs++;
        }

        public override bool NextPosition()
        {
            return ++enumIdx < numPairs;
        }

        public override int Freq()
        {
            return numPairs;
        }

        public override BytesRef Term => term;

        public override int StartOffset()
        {
            return startOffsets[enumIdx];
        }

        public override int EndOffset()
        {
            return endOffsets[enumIdx];
        }
    }
}
