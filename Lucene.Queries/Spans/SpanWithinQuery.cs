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
public sealed class SpanWithinQuery : SpanContainQuery
{
    /// <summary>
    /// Construct a SpanWithinQuery matching spans from <code>little</code> that are inside of <code>
    /// big</code>. This query has the boost of <code>little</code>. <code>big</code> and <code>little
    /// </code> must be in the same field.
    /// </summary>
    public SpanWithinQuery(SpanQuery big, SpanQuery little) : base(big, little)
    {
    }

    public override string ToString(string field)
    {
        return ToString(field, "SpanWithin");
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight bigWeight = big.CreateWeight(searcher, scoreMode, boost);
        SpanWeight littleWeight = little.CreateWeight(searcher, scoreMode, boost);
        return new SpanWithinWeight(this, searcher, scoreMode.NeedsScores() ? GetTermStates(bigWeight, littleWeight) : null, bigWeight, littleWeight, boost);
    }

    /// <summary>
    /// Creates SpanWithinQuery scorer instances
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class SpanWithinWeight : SpanContainWeight
    {
        public SpanWithinWeight(SpanWithinQuery pclass, IndexSearcher searcher, IDictionary<Term, TermStates> terms, SpanWeight bigWeight, SpanWeight littleWeight, float boost) : base(pclass, searcher, terms, bigWeight, littleWeight, boost)
        {
        }

        /// <summary>
        /// Return spans from <code>little</code> that are contained in a spans from <code>big</code>.
        /// The payload is from the spans of <code>little</code>.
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
            return new AnonymousContainSpans(big, little, little);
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
                while (littleSpans.NextStartPosition() != NO_MORE_POSITIONS)
                {
                    while (bigSpans.EndPosition() < littleSpans.EndPosition())
                    {
                        if (bigSpans.NextStartPosition() == NO_MORE_POSITIONS)
                        {
                            oneExhaustedInCurrentDoc = true;
                            return false;
                        }
                    }

                    if (bigSpans.StartPosition() <= littleSpans.StartPosition())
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
                    return littleSpans.StartPosition();
                }

                while (littleSpans.NextStartPosition() != NO_MORE_POSITIONS)
                {
                    while (bigSpans.EndPosition() < littleSpans.EndPosition())
                    {
                        if (bigSpans.NextStartPosition() == NO_MORE_POSITIONS)
                        {
                            oneExhaustedInCurrentDoc = true;
                            return NO_MORE_POSITIONS;
                        }
                    }

                    if (bigSpans.StartPosition() <= littleSpans.StartPosition())
                    {
                        return littleSpans.StartPosition();
                    }
                }

                oneExhaustedInCurrentDoc = true;
                return NO_MORE_POSITIONS;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return littleWeight.IsCacheable(ctx) && bigWeight.IsCacheable(ctx);
        }
    }

    public override object Clone()
    {
        throw new NotImplementedException();
    }
}