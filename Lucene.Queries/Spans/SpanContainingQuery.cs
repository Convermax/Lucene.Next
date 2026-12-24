using J2N;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Spans;

public sealed class SpanContainingQuery : SpanContainQuery
{
    /// <summary>
    /// Construct a SpanContainingQuery matching spans from <code>big</code> that contain at least one
    /// spans from <code>little</code>. This query has the boost of <code>big</code>. <code>big</code>
    /// and <code>little</code> must be in the same field.
    /// </summary>
    public SpanContainingQuery(SpanQuery big, SpanQuery little) : base(big, little)
    {
    }

    public override string ToString(string field)
    {
        return ToString(field, "SpanContaining");
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight bigWeight = big.CreateWeight(searcher, scoreMode, boost);
        SpanWeight littleWeight = little.CreateWeight(searcher, scoreMode, boost);
        return new SpanContainingWeight(this, searcher, scoreMode.NeedsScores() ? GetTermStates(bigWeight, littleWeight) : null, bigWeight, littleWeight, boost);
    }

    /// <summary>
    /// Creates SpanContainingQuery scorer instances
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class SpanContainingWeight : SpanContainWeight
    {
        public SpanContainingWeight(SpanContainingQuery pclass, IndexSearcher searcher, IDictionary<Term, TermStates> terms, SpanWeight bigWeight, SpanWeight littleWeight, float boost) : base(pclass, searcher, terms, bigWeight, littleWeight, boost)
        {
        }

        /// <summary>
        /// Return spans from <code>big</code> that contain at least one spans from <code>little</code>.
        /// The payload is from the spans of <code>big</code>.
        /// </summary>
        public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            List<Spans> containerContained = PrepareConjunction(context, requiredPostings);
            if (containerContained == null)
            {
                return null;
            }

            Spans big = containerContained[0];
            Spans little = containerContained[1];
            return new AnonymousContainSpans(big, little, big);
        }

        private sealed class AnonymousContainSpans : ContainSpans
        {
            public AnonymousContainSpans(Spans bigSpans, Spans littleSpans, Spans sourceSpans) : base(bigSpans, littleSpans, sourceSpans)
            {
            }

            internal override bool TwoPhaseCurrentDocMatches()
            {
                oneExhaustedInCurrentDoc = false;
                if (Asserts.Enabled && !(littleSpans.StartPosition() == -1))
                    throw new InvalidOperationException("littleSpans.StartPosition()==-1");
                while (bigSpans.NextStartPosition() != NO_MORE_POSITIONS)
                {
                    while (littleSpans.StartPosition() < bigSpans.StartPosition())
                    {
                        if (littleSpans.NextStartPosition() == NO_MORE_POSITIONS)
                        {
                            oneExhaustedInCurrentDoc = true;
                            return false;
                        }
                    }

                    if (bigSpans.EndPosition() >= littleSpans.EndPosition())
                    {
                        atFirstInCurrentDoc = true;
                        return true;
                    }
                }

                oneExhaustedInCurrentDoc = true;
                return false;
            }

            public override int NextStartPosition()
            {
                if (atFirstInCurrentDoc)
                {
                    atFirstInCurrentDoc = false;
                    return bigSpans.StartPosition();
                }

                while (bigSpans.NextStartPosition() != NO_MORE_POSITIONS)
                {
                    while (littleSpans.StartPosition() < bigSpans.StartPosition())
                    {
                        if (littleSpans.NextStartPosition() == NO_MORE_POSITIONS)
                        {
                            oneExhaustedInCurrentDoc = true;
                            return NO_MORE_POSITIONS;
                        }
                    }

                    if (bigSpans.EndPosition() >= littleSpans.EndPosition())
                    {
                        return bigSpans.StartPosition();
                    }
                }

                oneExhaustedInCurrentDoc = true;
                return NO_MORE_POSITIONS;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return bigWeight.IsCacheable(ctx) && littleWeight.IsCacheable(ctx);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Spans spans = GetSpans(context, Postings.POSITIONS);
            if (spans == null)
            {
                return null;
            }

            NumericDocValues norms = context.Reader().GetNormValues(field);
            var scorer = new SpanScorer(spans, GetSimScorer(), norms);
            return new DefaultScorerSupplier(scorer);
        }
    }

    public override object Clone()
    {
        throw new NotImplementedException();
    }
}
