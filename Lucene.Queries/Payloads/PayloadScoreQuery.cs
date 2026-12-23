using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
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

namespace Lucene.Queries.Payloads;
public class PayloadScoreQuery : SpanQuery
{
    private readonly SpanQuery wrappedQuery;
    private readonly PayloadFunction function;
    private readonly PayloadDecoder.ComputePayloadFactor decoder;
    private readonly bool includeSpanScore;
    /// <summary>
    /// Creates a new PayloadScoreQuery
    /// </summary>
    /// <param name = "wrappedQuery">the query to wrap</param>
    /// <param name = "function">a PayloadFunction to use to modify the scores</param>
    /// <param name = "decoder">a PayloadDecoder to convert payloads into float values</param>
    /// <param name = "includeSpanScore">include both span score and payload score in the scoring algorithm</param>
    public PayloadScoreQuery(SpanQuery wrappedQuery, PayloadFunction function, PayloadDecoder.ComputePayloadFactor decoder, bool includeSpanScore)
    {
        this.wrappedQuery = Objects.RequireNonNull(wrappedQuery);
        this.function = Objects.RequireNonNull(function);
        this.decoder = Objects.RequireNonNull(decoder);
        this.includeSpanScore = includeSpanScore;
    }

    /// <summary>
    /// Creates a new PayloadScoreQuery that includes the underlying span scores
    /// </summary>
    /// <param name = "wrappedQuery">the query to wrap</param>
    /// <param name = "function">a PayloadFunction to use to modify the scores</param>
    public PayloadScoreQuery(SpanQuery wrappedQuery, PayloadFunction function, PayloadDecoder.ComputePayloadFactor decoder) : this(wrappedQuery, function, decoder, true)
    {
    }

    public override string GetField()
    {
        return wrappedQuery.GetField();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query matchRewritten = wrappedQuery.Rewrite(indexSearcher);
        if (wrappedQuery != matchRewritten && matchRewritten is SpanQuery sq)
        {
            return new PayloadScoreQuery(sq, function, decoder, includeSpanScore);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        wrappedQuery.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("PayloadScoreQuery(");
        buffer.Append(wrappedQuery.ToString(field));
        buffer.Append(", function: ");
        buffer.Append(function.GetType().GetSimpleName());
        buffer.Append(", includeSpanScore: ");
        buffer.Append(JavaText.Format(includeSpanScore));
        buffer.Append(")");
        return buffer.ToString();
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight innerWeight = wrappedQuery.CreateWeight(searcher, scoreMode, boost);
        if (!scoreMode.NeedsScores())
        {
            return innerWeight;
        }

        return new PayloadSpanWeight(this, searcher, innerWeight, boost);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((PayloadScoreQuery)(other));
    }

    private bool EqualsTo(PayloadScoreQuery other)
    {
        return wrappedQuery.Equals(other.wrappedQuery) && function.Equals(other.function) && (includeSpanScore == other.includeSpanScore) && Objects.Equals(decoder, other.decoder);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(wrappedQuery?.GetHashCode() ?? 0, function?.GetHashCode() ?? 0, decoder?.GetHashCode() ?? 0, includeSpanScore.GetHashCode());
    }

    private class PayloadSpanWeight : SpanWeight
    {
        private readonly SpanWeight innerWeight;
        public PayloadSpanWeight(PayloadScoreQuery pclass, IndexSearcher searcher, SpanWeight innerWeight, float boost) : base(pclass, searcher, null, boost)
        {
            this.pclass = pclass;
            this.innerWeight = innerWeight;
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            innerWeight.ExtractTermStates(contexts);
        }

        public override Lucene.Queries.Spans.Spans GetSpans(LeafReaderContext ctx, Postings requiredPostings)
        {
            return innerWeight.GetSpans(ctx, requiredPostings.AtLeast(Postings.PAYLOADS));
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return innerWeight.IsCacheable(ctx);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            PayloadSpanScorer scorer = (PayloadSpanScorer)(Scorer(context));
            if (scorer == null || scorer.GetEnumerator().Advance(doc) != doc)
                return Explanation.NoMatch("No match");
            // force freq calculation
            scorer.Score();
            Explanation payloadExpl = scorer.GetPayloadExplanation();
            if (this.pclass.includeSpanScore)
            {
                SpanWeight innerWeight = this.innerWeight;
                Explanation innerExpl = innerWeight.Explain(context, doc);
                return Explanation.Match(scorer.ScoreCurrentDoc(), "PayloadSpanQuery, product of:", innerExpl, payloadExpl);
            }

            return scorer.GetPayloadExplanation();
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Spans.Spans spans = GetSpans(context, Postings.PAYLOADS);
            if (spans == null)
            {
                return null;
            }

            NumericDocValues norms = context.Reader().GetNormValues(field);
            PayloadSpans payloadSpans = new PayloadSpans(this.pclass, spans, this.pclass.decoder);
            var scorer = new PayloadSpanScorer(this.pclass, payloadSpans, innerWeight.GetSimScorer(), norms);
            return new DefaultScorerSupplier(scorer);
        }

        private readonly PayloadScoreQuery pclass;
    }

    private class PayloadSpans : FilterSpans, SpanCollector
    {
        private readonly PayloadDecoder.ComputePayloadFactor decoder;
        public int payloadsSeen;
        public float payloadScore;
        public PayloadSpans(PayloadScoreQuery pclass, Lucene.Queries.Spans.Spans @in, PayloadDecoder.ComputePayloadFactor decoder) : base(@in)
        {
            this.pclass = pclass;
            this.decoder = decoder;
        }

        protected override AcceptStatus Accept(Lucene.Queries.Spans.Spans candidate)
        {
            return AcceptStatus.YES;
        }

        protected internal override void DoStartCurrentDoc()
        {
            payloadScore = 0;
            payloadsSeen = 0;
        }

        public virtual void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            BytesRef payload = postings.GetPayload();
            float payloadFactor = decoder(payload);
            payloadScore = this.pclass.function.CurrentScore(DocID(), this.pclass.GetField(), @in.StartPosition(), @in.EndPosition(), payloadsSeen, payloadScore, payloadFactor);
            payloadsSeen++;
        }

        public virtual void Reset()
        {
        }

        protected internal override void DoCurrentSpans()
        {
            @in.Collect(this);
        }

        private readonly PayloadScoreQuery pclass;
    }

    private class PayloadSpanScorer : SpanScorer
    {
        private readonly PayloadSpans spans;
        internal PayloadSpanScorer(PayloadScoreQuery pclass, PayloadSpans spans, Lucene.Search.Similarities.Similarity.SimScorer scorer, NumericDocValues norms) : base(spans, scorer, norms)
        {
            this.pclass = pclass;
            this.spans = spans;
        }

        protected virtual float GetPayloadScore()
        {
            float score = this.pclass.function.DocScore(DocID(), this.pclass.GetField(), spans.payloadsSeen, spans.payloadScore);
            if (score >= 0 == false)
            {
                return 0;
            }
            else
            {
                return score;
            }
        }

        public virtual Explanation GetPayloadExplanation()
        {
            Explanation expl = this.pclass.function.Explain(DocID(), this.pclass.GetField(), spans.payloadsSeen, spans.payloadScore);
            if (expl.GetValue().FloatValue() < 0)
            {
                expl = Explanation.Match(0, "truncated score, max of:", Explanation.Match(0F, "minimum score"), expl);
            }
            else if (float.IsNaN(expl.GetValue().FloatValue()))
            {
                expl = Explanation.Match(0, "payload score, computed as (score == NaN ? 0 : score) since NaN is an illegal score from:", expl);
            }

            return expl;
        }

        protected virtual float GetSpanScore()
        {
            return base.ScoreCurrentDoc();
        }

        public override float ScoreCurrentDoc()
        {
            if (this.pclass.includeSpanScore)
            {
                return GetSpanScore() * GetPayloadScore();
            }

            return GetPayloadScore();
        }

        private readonly PayloadScoreQuery pclass;
    }
}