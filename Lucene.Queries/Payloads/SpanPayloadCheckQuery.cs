using Lucene.Index;
using Lucene.Queries.Spans;
using static Lucene.Queries.Spans.FilterSpans;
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

namespace Lucene.Queries.Payloads;
public class SpanPayloadCheckQuery : SpanQuery
{
    protected readonly IList<BytesRef> payloadToMatch;
    protected readonly SpanQuery match;
    protected readonly MatchOperation operation;
    protected readonly PayloadType payloadType;
    /// <summary>
    /// The payload type. This specifies the decoding of the ByteRef for the payload.
    /// </summary>
    public enum PayloadType
    {
        /// <summary>
        /// INT is for a 4 byte payload that is a packed integer
        /// </summary>
        INT,
        /// <summary>
        /// FLOAT is a 4 byte payload decoded to a float(32bit).
        /// </summary>
        FLOAT,
        /// <summary>
        /// STRING is a UTF8 encoded string, decoded from the byte array
        /// </summary>
        STRING
    }

    /// <summary>
    /// The payload type. This specifies the decoding of the ByteRef for the payload.
    /// </summary>
    public enum MatchOperation
    {
        /// <summary>
        /// Checks for binary equality of the byte array (default)
        /// </summary>
        EQ,
        /// <summary>
        /// GT Matches if the payload value is greater than the reference
        /// </summary>
        GT,
        /// <summary>
        /// GTE Matches if the payload value is greater than or equal to the reference
        /// </summary>
        GTE,
        /// <summary>
        /// LT Matches if the payload value is less than the reference
        /// </summary>
        LT,
        /// <summary>
        /// LTE Matches if the payload value is less than or equal to the reference
        /// </summary>
        LTE
    }

    /// <summary>
    /// </summary>
    /// <param name = "match">The underlying {@link SpanQuery} to check</param>
    /// <param name = "payloadToMatch">The {@link java.util.List} of payloads to match</param>
    public SpanPayloadCheckQuery(SpanQuery match, IList<BytesRef> payloadToMatch) : this(match, payloadToMatch, PayloadType.STRING, MatchOperation.EQ)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "match">The underlying {@link SpanQuery} to check</param>
    /// <param name = "payloadToMatch">The {@link java.util.List} of payloads to match</param>
    /// <param name = "operation">The equality check, lt, lte, gt, gte, or eq. Defaults to eq for equals)</param>
    /// <param name = "payloadType">specify if the format of the bytes in the payload (String, Integer, or
    ///     Float)</param>
    public SpanPayloadCheckQuery(SpanQuery match, IList<BytesRef> payloadToMatch, PayloadType payloadType, MatchOperation operation)
    {
        this.match = match;
        this.payloadToMatch = payloadToMatch;
        this.payloadType = payloadType;
        this.operation = operation;
    }

    public override string GetField()
    {
        return match.GetField();
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight matchWeight = match.CreateWeight(searcher, scoreMode, boost);
        return new SpanPayloadCheckWeight(this, searcher, scoreMode.NeedsScores() ? GetTermStates(matchWeight) : null, matchWeight, boost, payloadType);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query matchRewritten = match.Rewrite(indexSearcher);
        if (match != matchRewritten && matchRewritten is SpanQuery sq)
        {
            return new SpanPayloadCheckQuery(sq, payloadToMatch, payloadType, operation);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(match.GetField()))
        {
            match.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
        }
    }

    /// <summary>
    /// Weight that pulls its Spans using a PayloadSpanCollector
    /// </summary>
    public class SpanPayloadCheckWeight : SpanWeight
    {
        private readonly SpanPayloadCheckQuery pclass;
        internal readonly SpanWeight matchWeight;
        public SpanPayloadCheckWeight(SpanPayloadCheckQuery pclass, IndexSearcher searcher, IDictionary<Term, TermStates> termStates, SpanWeight matchWeight, float boost, PayloadType payloadType) : base(pclass, searcher, termStates, boost)
        {
            this.pclass = pclass;
            this.matchWeight = matchWeight;
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            matchWeight.ExtractTermStates(contexts);
        }

        public override Lucene.Queries.Spans.Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            PayloadChecker collector = new PayloadChecker(pclass);
            Spans.Spans matchSpans = matchWeight.GetSpans(context, requiredPostings.AtLeast(Postings.PAYLOADS));
            return (matchSpans == null) ? null : new AnonymousFilterSpans(matchSpans, collector);
        }

        private sealed class AnonymousFilterSpans : FilterSpans
        {
            protected override AcceptStatus Accept(Lucene.Queries.Spans.Spans candidate)
            {
                collector.Reset();
                candidate.Collect(collector);
                return collector.Match();
            }

            private readonly Lucene.Queries.Spans.Spans matchSpans;
            private readonly PayloadChecker collector;
            public AnonymousFilterSpans(Lucene.Queries.Spans.Spans matchSpans, PayloadChecker collector) : base(matchSpans)
            {
                this.matchSpans = matchSpans;
                this.collector = collector;
            }
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            if (field == null)
            {
                return null;
            }

            Terms terms = context.Reader().Terms(field);
            if (terms != null && terms.HasPositions() == false)
            {
                throw new InvalidOperationException("field \"" + field + "\" was indexed without position data; cannot run SpanQuery (query=" + this.parentQuery + ")");
            }

            Spans.Spans spans = GetSpans(context, Postings.PAYLOADS);
            if (spans == null)
            {
                return null;
            }

            NumericDocValues norms = context.Reader().GetNormValues(field);
            var scorer = new SpanScorer(spans, GetSimScorer(), norms);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return matchWeight.IsCacheable(ctx);
        }
    }

    private class PayloadChecker : SpanCollector
    {
        private int upto = 0;
        private bool matches = true;
        private readonly PayloadMatcher payloadMatcher;
        public virtual void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            if (!matches)
            {
                return;
            }

            if (upto >= this.pclass.payloadToMatch.Count)
            {
                matches = false;
                return;
            }

            BytesRef payload = postings.GetPayload();
            if (this.pclass.payloadToMatch[upto] == null)
            {
                matches = payload == null;
                upto++;
                return;
            }

            if (payload == null)
            {
                matches = false;
                upto++;
                return;
            }

            matches = payloadMatcher.ComparePayload(this.pclass.payloadToMatch[upto], payload);
            upto++;
        }

        internal virtual AcceptStatus Match()
        {
            return matches && upto == this.pclass.payloadToMatch.Count ? AcceptStatus.YES : AcceptStatus.NO;
        }

        public virtual void Reset()
        {
            this.upto = 0;
            this.matches = true;
        }

        private readonly SpanPayloadCheckQuery pclass;

        public PayloadChecker(SpanPayloadCheckQuery pclass)
        {
            this.pclass = pclass;
            payloadMatcher = PayloadMatcherFactory.CreateMatcherForOpAndType(this.pclass.payloadType, this.pclass.operation);
        }
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("SpanPayloadCheckQuery(");
        buffer.Append(match.ToString(field));
        buffer.Append(", payloadRef: ");
        foreach (BytesRef bytes in payloadToMatch)
        {
            buffer.Append(Term.ToString(bytes));
            buffer.Append(';');
        }

        buffer.Append(", payloadType:").Append(payloadType).Append(";");
        buffer.Append(", operation:").Append(operation).Append(";");
        buffer.Append(")");
        return buffer.ToString();
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && payloadToMatch.Equals(((SpanPayloadCheckQuery)(other)).payloadToMatch) && match.Equals(((SpanPayloadCheckQuery)(other)).match) && operation.Equals(((SpanPayloadCheckQuery)(other)).operation) && payloadType.Equals(((SpanPayloadCheckQuery)(other)).payloadType);
    }

    public override int GetHashCode()
    {
        int result = ClassHash();
        result = 31 * result + Objects.GetHashCode(match);
        result = 31 * result + Objects.GetHashCode(payloadToMatch);
        result = 31 * result + Objects.GetHashCode(operation);
        result = 31 * result + Objects.GetHashCode(payloadType);
        return result;
    }
}