using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Intervals;

internal class TermIntervalsSource : IntervalsSource
{
    internal readonly BytesRef term;
    internal TermIntervalsSource(BytesRef term)
    {
        this.term = term;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        Terms terms = ctx.Reader().Terms(field);
        if (terms == null)
        {
            return null;
        }

        if (terms.HasPositions() == false)
        {
            throw new ArgumentException("Cannot create an IntervalIterator over field " + field + " because it has no indexed positions");
        }

        TermsEnum te = terms.GetEnumerator();
        if (te.SeekExact(term) == false)
        {
            return null;
        }

        return Intervals(term, te);
    }

    internal static IntervalIterator Intervals(BytesRef term, TermsEnum te)
    {
        PostingsEnum pe = te.Postings(null, PostingsEnum.POSITIONS);
        float cost = TermPositionsCost(te);
        return new AnonymousIntervalIterator(term, pe, cost);
    }

    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        public override int DocID()
        {
            return pe.DocID();
        }

        public override int NextDoc()
        {
            int doc = pe.NextDoc();
            Reset();
            return doc;
        }

        public override int Advance(int target)
        {
            int doc = pe.Advance(target);
            Reset();
            return doc;
        }

        public override long Cost()
        {
            return pe.Cost();
        }

        internal int pos = -1, upto;
        public override int Start()
        {
            return pos;
        }

        public override int End()
        {
            return pos;
        }

        public override int Gaps()
        {
            return 0;
        }

        public override int NextInterval()
        {
            if (upto <= 0)
            {
                return pos = NO_MORE_INTERVALS;
            }

            upto--;
            return pos = pe.NextPosition();
        }

        public override float MatchCost()
        {
            return cost;
        }

        private void Reset()
        {
            if (pe.DocID() == NO_MORE_DOCS)
            {
                upto = -1;
                pos = NO_MORE_INTERVALS;
            }
            else
            {
                upto = pe.Freq();
                pos = -1;
            }
        }

        public override string ToString()
        {
            return term.Utf8ToString() + ":" + base.ToString();
        }

        private readonly BytesRef term;
        private readonly PostingsEnum pe;
        private readonly float cost;
        public AnonymousIntervalIterator(BytesRef term, PostingsEnum pe, float cost)
        {
            this.term = term;
            this.pe = pe;
            this.cost = cost;
        }
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        Terms terms = ctx.Reader().Terms(field);
        if (terms == null)
        {
            return null;
        }

        if (terms.HasPositions() == false)
        {
            throw new ArgumentException("Cannot create an IntervalIterator over field " + field + " because it has no indexed positions");
        }

        TermsEnum te = terms.GetEnumerator();
        if (te.SeekExact(term) == false)
        {
            return null;
        }

        return Matches(te, doc, field);
    }

    internal static IIntervalMatchesIterator Matches(TermsEnum te, int doc, string field)
    {
        TermQuery query = new TermQuery(new Term(field, te.Term()));
        PostingsEnum pe = te.Postings(null, PostingsEnum.OFFSETS);
        if (pe.Advance(doc) != doc)
        {
            return null;
        }

        return new AnonymousIntervalMatchesIterator(pe, query);
    }

    private sealed class AnonymousIntervalMatchesIterator : IIntervalMatchesIterator
    {
        public int Gaps()
        {
            return 0;
        }

        public int Width()
        {
            return 1;
        }

        internal int upto;
        internal int pos = -1;
        public bool Next()
        {
            if (upto <= 0)
            {
                pos = IntervalIterator.NO_MORE_INTERVALS;
                return false;
            }

            upto--;
            pos = pe.NextPosition();
            return true;
        }

        public int StartPosition()
        {
            return pos;
        }

        public int EndPosition()
        {
            return pos;
        }

        public int StartOffset()
        {
            return pe.StartOffset();
        }

        public int EndOffset()
        {
            return pe.EndOffset();
        }

        public IMatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query GetQuery()
        {
            return query;
        }

        private readonly PostingsEnum pe;
        private readonly TermQuery query;
        public AnonymousIntervalMatchesIterator(PostingsEnum pe, TermQuery query)
        {
            this.pe = pe;
            this.query = query;
            upto = pe.Freq();
        }
    }

    public override int MinExtent()
    {
        return 1;
    }

    public override int MaxExtent()
    {
        return 1;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.Singleton<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(term);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        TermIntervalsSource that = (TermIntervalsSource)o;
        return Objects.Equals(term, that.term);
    }

    public override string ToString()
    {
        return term.Utf8ToString();
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        visitor.ConsumeTerms(new IntervalQuery(field, this), new Term(field, term));
    }

    /// <summary>
    /// <para>
    /// A guess of the average number of simple operations for the initial seek and buffer refill per
    /// document for the positions of a term. See also <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum.NextPosition()"/>.
    /// </para>
    /// <para>
    /// Aside: Instead of being constant this could depend among others on <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsFormat.BLOCK_SIZE"/>, <c>TermsEnum.DocFreq()</c>, <c>TermsEnum.TotalTermFreq()</c>, <c>DocIdSetIterator.Cost()</c> (expected number of matching docs),
    /// <c>LeafReader.MaxDoc()</c> (total number of docs in the segment), and the seek time and block
    /// size of the device storing the index.
    /// </para>
    /// </summary>
    private static readonly int TERM_POSNS_SEEK_OPS_PER_DOC = 256;
    /// <summary>
    /// Number of simple operations in <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum.NextPosition()"/>
    /// when no seek or buffer refill is done.
    /// </summary>
    private static readonly int TERM_OPS_PER_POS = 7;
    /// <summary>
    /// Returns an expected cost in simple operations of processing the occurrences of a term in a
    /// document that contains the term. This is for use by <c>TwoPhaseIterator.MatchCost</c>
    /// implementations.
    /// </summary>
    /// <param name="termsEnum">The term is the term at which this TermsEnum is positioned.</param>
    internal static float TermPositionsCost(TermsEnum termsEnum)
    {
        // TODO: When intervals move to core, refactor to use the copy of this in PhraseQuery
        int docFreq = termsEnum.DocFreq();
        if (Asserts.Enabled && !(docFreq > 0))
            throw new InvalidOperationException("docFreq>0");
        long totalTermFreq = termsEnum.TotalTermFreq();
        float expOccurrencesInMatchingDoc = totalTermFreq / (float)docFreq;
        return TERM_POSNS_SEEK_OPS_PER_DOC + expOccurrencesInMatchingDoc * TERM_OPS_PER_POS;
    }
}
