using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Intervals;

internal class PayloadFilteredTermIntervalsSource : IntervalsSource
{
    internal readonly BytesRef term;
    internal readonly Predicate<BytesRef> filter;
    internal PayloadFilteredTermIntervalsSource(BytesRef term, Predicate<BytesRef> filter)
    {
        this.term = term;
        this.filter = filter;
    }

    public override IntervalIterator GetIntervals(string field, LeafReaderContext ctx)
    {
        Terms terms = ctx.Reader.GetTerms(field);
        if (terms == null)
        {
            return null;
        }

        if (terms.HasPositions == false)
        {
            throw new ArgumentException("Cannot create an IntervalIterator over field " + field + " because it has no indexed positions");
        }

        if (terms.HasPayloads == false)
        {
            throw new ArgumentException("Cannot create a payload-filtered iterator over field " + field + " because it has no indexed payloads");
        }

        TermsEnum te = terms.GetIterator();
        if (te.SeekExact(term) == false)
        {
            return null;
        }

        return GetIntervals(te);
    }

    private IntervalIterator GetIntervals(TermsEnum te)
    {
        PostingsEnum pe = te.GetPostings(null, PostingsEnum.Payloads);
        float cost = TermIntervalsSource.GetTermPositionsCost(te);
        return new AnonymousIntervalIterator(this, pe, cost);
    }

    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        public override int DocID => pe.DocID;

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

        public override long Cost => pe.Cost;

        internal int pos = -1, upto;
        public override int Start => pos;

        public override int End => pos;

        public override int Gaps => 0;

        public override int NextInterval()
        {
            do
            {
                if (upto <= 0)
                {
                    return pos = NoMoreIntervals;
                }

                upto--;
                pos = pe.NextPosition();
            }
            while (this.pclass.filter.Test(pe.GetPayload()) == false);
            return pos;
        }

        public override float MatchCost => cost;

        private void Reset()
        {
            if (pe.DocID == NoMoreDocs)
            {
                upto = -1;
                pos = NoMoreIntervals;
            }
            else
            {
                upto = pe.Freq;
                pos = -1;
            }
        }

        public override string ToString()
        {
            return this.pclass.term.Utf8ToString() + ":" + base.ToString();
        }

        private readonly PayloadFilteredTermIntervalsSource pclass;
        private readonly PostingsEnum pe;
        private readonly float cost;
        public AnonymousIntervalIterator(PayloadFilteredTermIntervalsSource pclass, PostingsEnum pe, float cost)
        {
            this.pclass = pclass;
            this.pe = pe;
            this.cost = cost;
        }
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        Terms terms = ctx.Reader.GetTerms(field);
        if (terms == null)
        {
            return null;
        }

        if (terms.HasPositions == false)
        {
            throw new ArgumentException("Cannot create an IntervalIterator over field " + field + " because it has no indexed positions");
        }

        if (terms.HasPayloads == false)
        {
            throw new ArgumentException("Cannot create a payload-filtered iterator over field " + field + " because it has no indexed payloads");
        }

        TermsEnum te = terms.GetIterator();
        if (te.SeekExact(term) == false)
        {
            return null;
        }

        return Matches(te, doc);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        visitor.ConsumeTerms(new IntervalQuery(field, this), new Term(field, term));
    }

    private IIntervalMatchesIterator Matches(TermsEnum te, int doc)
    {
        PostingsEnum pe = te.GetPostings(null, PostingsEnum.All);
        if (pe.Advance(doc) != doc)
        {
            return null;
        }

        return new AnonymousIntervalMatchesIterator(this, pe);
    }

    private sealed class AnonymousIntervalMatchesIterator : IIntervalMatchesIterator
    {
        public int Gaps => 0;

        public int Width => 1;

        internal int upto;
        internal int pos = -1;
        public bool Next()
        {
            do
            {
                if (upto <= 0)
                {
                    pos = IntervalIterator.NoMoreIntervals;
                    return false;
                }

                upto--;
                pos = pe.NextPosition();
            }
            while (this.pclass.filter.Test(pe.GetPayload()) == false);
            return true;
        }

        public int StartPosition => pos;

        public int EndPosition => pos;

        public int StartOffset => pe.StartOffset;

        public int EndOffset => pe.EndOffset;

        public IMatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query Query
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        private readonly PayloadFilteredTermIntervalsSource pclass;
        private readonly PostingsEnum pe;
        public AnonymousIntervalMatchesIterator(PayloadFilteredTermIntervalsSource pclass, PostingsEnum pe)
        {
            this.pclass = pclass;
            this.pe = pe;
            upto = pe.Freq;
        }
    }

    public override int MinExtent => 1;

    public override int MaxExtent => 1;

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.SingletonList<IntervalsSource>(this);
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
        PayloadFilteredTermIntervalsSource that = (PayloadFilteredTermIntervalsSource)o;
        return Objects.Equals(term, that.term);
    }

    public override string ToString()
    {
        return "PAYLOAD_FILTERED(" + term.Utf8ToString() + ")";
    }
}
