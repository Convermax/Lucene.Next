using Lucene.Index;
using Lucene.Search;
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