using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Spans;

/// <summary>
/// Matches spans containing a term. This should not be used for terms that are indexed at position
/// Integer.MAX_VALUE.
/// </summary>
public class SpanTermQuery : SpanQuery
{
    protected readonly Term term;
    protected readonly TermStates termStates;
    /// <summary>
    /// Construct a SpanTermQuery matching the named term's spans.
    /// </summary>
    public SpanTermQuery(Term term)
    {
        this.term = Objects.RequireNonNull(term);
        this.termStates = null;
    }

    /// <summary>
    /// Expert: Construct a SpanTermQuery matching the named term's spans, using the provided
    /// TermStates
    /// </summary>
    public SpanTermQuery(Term term, TermStates termStates)
    {
        this.term = Objects.RequireNonNull(term);
        this.termStates = termStates;
    }

    /// <summary>
    /// Return the term whose spans are matched.
    /// </summary>
    public virtual Term GetTerm()
    {
        return term;
    }

    /// <summary>
    /// Returns the <see cref="TermStates"/> passed to the constructor, or null if it was not passed.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual TermStates GetTermStates()
    {
        return termStates;
    }

    public override string GetField()
    {
        return term.Field();
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        TermStates context;
        IndexReaderContext topContext = searcher.GetTopReaderContext();
        if (termStates == null || termStates.WasBuiltFor(topContext) == false)
        {
            context = TermStates.Build(searcher, term, scoreMode.NeedsScores());
        }
        else
        {
            context = termStates;
        }

        return new SpanTermWeight(this, context, searcher, scoreMode.NeedsScores() ? Collections.SingletonMap(term, context) : null, boost);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(term.Field()))
        {
            visitor.ConsumeTerms(this, term);
        }
    }

    /// <summary>
    /// Creates SpanTermQuery scorer instances
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public class SpanTermWeight : SpanWeight
    {
        internal readonly TermStates termStates;
        public SpanTermWeight(SpanTermQuery pclass, TermStates termStates, IndexSearcher searcher, IDictionary<Term, TermStates> terms, float boost) : base(pclass, searcher, terms, boost)
        {
            this.pclass = pclass;
            this.termStates = termStates;
            if (Asserts.Enabled && !(termStates != null))
                throw new InvalidOperationException("TermStates must not be null");
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            contexts.Put(this.pclass.term, termStates);
        }

        public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            if (Asserts.Enabled && !termStates.WasBuiltFor(ReaderUtil.GetTopLevelContext(context)))
                throw new InvalidOperationException("The top-reader used to create Weight is not the same as the current reader's top-reader (" + ReaderUtil.GetTopLevelContext(context));
            IOSupplier<TermState> supplier = termStates[context];
            TermState state = supplier == null ? null : supplier();
            if (state == null)
            {
                // term is not present in that reader
                if (Asserts.Enabled && !(context.Reader().DocFreq(this.pclass.term) == 0))
                    throw new InvalidOperationException("no termstate found but term exists in reader term=" + this.pclass.term);
                return null;
            }

            Terms terms = context.Reader().Terms(this.pclass.term.Field());
            if (terms == null)
                return null;
            if (terms.HasPositions() == false)
                throw new InvalidOperationException("field \"" + this.pclass.term.Field() + "\" was indexed without position data; cannot run SpanTermQuery (term=" + this.pclass.term.Text() + ")");
            TermsEnum termsEnum = terms.GetEnumerator();
            termsEnum.SeekExact(this.pclass.term.Bytes(), state);
            PostingsEnum postings = termsEnum.Postings(null, requiredPostings.GetRequiredPostings());
            float positionsCost = TermPositionsCost(termsEnum) * PHRASE_TO_SPAN_TERM_POSITIONS_COST;
            return new TermSpans(postings, this.pclass.term, positionsCost);
        }

        private readonly SpanTermQuery pclass;
    }

    /// <summary>
    /// A guess of the relative cost of dealing with the term positions when using a SpanNearQuery
    /// instead of a PhraseQuery.
    /// </summary>
    private static readonly float PHRASE_TO_SPAN_TERM_POSITIONS_COST = 4.0F;
    private static readonly int TERM_POSNS_SEEK_OPS_PER_DOC = 128;
    private static readonly int TERM_OPS_PER_POS = 7;
    /// <summary>
    /// Returns an expected cost in simple operations of processing the occurrences of a term in a
    /// document that contains the term.
    /// </summary>
    /// <param name="termsEnum"><para>
    /// The term is the term at which this TermsEnum is positioned.
    /// </para>
    /// <para>
    /// This is a copy of org.apache.lucene.search.PhraseQuery.termPositionsCost(). <br/>
    ///     TODO: keep only a single copy of this method and the constants used in it when
    ///     SpanTermQuery moves to the o.a.l.search package.
    /// </para></param>
    internal static float TermPositionsCost(TermsEnum termsEnum)
    {
        int docFreq = termsEnum.DocFreq();
        if (Asserts.Enabled && !(docFreq > 0))
            throw new InvalidOperationException("docFreq>0");
        long totalTermFreq = termsEnum.TotalTermFreq();
        if (Asserts.Enabled && !(totalTermFreq > 0))
            throw new InvalidOperationException("totalTermFreq>0");
        float expOccurrencesInMatchingDoc = totalTermFreq / (float)docFreq;
        return TERM_POSNS_SEEK_OPS_PER_DOC + expOccurrencesInMatchingDoc * TERM_OPS_PER_POS;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (term.Field().Equals(field))
            buffer.Append(term.Text());
        else
            buffer.Append(term.ToString());
        return buffer.ToString();
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ term.GetHashCode();
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && term.Equals(((SpanTermQuery)other).term);
    }
}
