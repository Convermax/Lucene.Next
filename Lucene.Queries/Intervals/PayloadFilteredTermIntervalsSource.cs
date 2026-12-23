using Lucene.Index;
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

        if (terms.HasPayloads() == false)
        {
            throw new ArgumentException("Cannot create a payload-filtered iterator over field " + field + " because it has no indexed payloads");
        }

        Lucene.Index.TermsEnum te = terms.GetEnumerator();
        if (te.SeekExact(term) == false)
        {
            return null;
        }

        return Intervals(te);
    }

    private IntervalIterator Intervals(Lucene.Index.TermsEnum te)
    {
        PostingsEnum pe = te.Postings(null, PostingsEnum.PAYLOADS);
        float cost = TermIntervalsSource.TermPositionsCost(te);
        return new AnonymousIntervalIterator(this, pe, cost);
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
            do
            {
                if (upto <= 0)
                {
                    return pos = NO_MORE_INTERVALS;
                }

                upto--;
                pos = pe.NextPosition();
            }
            while (this.pclass.filter.Test(pe.GetPayload()) == false);
            return pos;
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

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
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

        if (terms.HasPayloads() == false)
        {
            throw new ArgumentException("Cannot create a payload-filtered iterator over field " + field + " because it has no indexed payloads");
        }

        Lucene.Index.TermsEnum te = terms.GetEnumerator();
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

    private IntervalMatchesIterator Matches(Lucene.Index.TermsEnum te, int doc)
    {
        PostingsEnum pe = te.Postings(null, PostingsEnum.ALL);
        if (pe.Advance(doc) != doc)
        {
            return null;
        }

        return new AnonymousIntervalMatchesIterator(this, pe);
    }

    private sealed class AnonymousIntervalMatchesIterator : IntervalMatchesIterator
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
            do
            {
                if (upto <= 0)
                {
                    pos = IntervalIterator.NO_MORE_INTERVALS;
                    return false;
                }

                upto--;
                pos = pe.NextPosition();
            }
            while (this.pclass.filter.Test(pe.GetPayload()) == false);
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

        public MatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query GetQuery()
        {
            throw new NotSupportedException();
        }

        private readonly PayloadFilteredTermIntervalsSource pclass;
        private readonly PostingsEnum pe;
        public AnonymousIntervalMatchesIterator(PayloadFilteredTermIntervalsSource pclass, PostingsEnum pe)
        {
            this.pclass = pclass;
            this.pe = pe;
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
        PayloadFilteredTermIntervalsSource that = (PayloadFilteredTermIntervalsSource)(o);
        return Objects.Equals(term, that.term);
    }

    public override string ToString()
    {
        return "PAYLOAD_FILTERED(" + term.Utf8ToString() + ")";
    }
}