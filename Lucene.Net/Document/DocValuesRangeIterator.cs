using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Document;
internal sealed class DocValuesRangeIterator : TwoPhaseIterator
{
    internal enum Match
    {
        /// <summary>
        /// None of the documents in the range match
        /// </summary>
        NO,
        /// <summary>
        /// Document values need to be checked to verify matches
        /// </summary>
        MAYBE,
        /// <summary>
        /// All documents in the range that have a value match
        /// </summary>
        IF_DOC_HAS_VALUE,
        /// <summary>
        /// All docs in the range match
        /// </summary>
        YES
    }

    private readonly Approximation approximation;
    private readonly TwoPhaseIterator innerTwoPhase;
    internal DocValuesRangeIterator(TwoPhaseIterator twoPhase, DocValuesSkipper skipper, long lowerValue, long upperValue) : base(new Approximation(twoPhase.Approximation(), skipper, lowerValue, upperValue))
    {
        this.approximation = (Approximation)(Approximation());
        this.innerTwoPhase = twoPhase;
    }

    internal class Approximation : DocIdSetIterator
    {
        private readonly DocIdSetIterator innerApproximation;
        private readonly DocValuesSkipper skipper;
        private readonly long lowerValue;
        private readonly long upperValue;
        private int doc = -1;
        // Track a decision for all doc IDs between the current doc ID and upTo inclusive.
        internal Match match = Match.MAYBE;
        internal int upTo = -1;
        internal Approximation(DocIdSetIterator innerApproximation, DocValuesSkipper skipper, long lowerValue, long upperValue)
        {
            this.innerApproximation = innerApproximation;
            this.skipper = skipper;
            this.lowerValue = lowerValue;
            this.upperValue = upperValue;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int Advance(int target)
        {
            while (true)
            {
                if (target > upTo)
                {
                    skipper.Advance(target);
                    // moved to a block that doesn't contain `target`.
                    target = Math.Max(target, skipper.MinDocID(0));
                    if (target == NO_MORE_DOCS)
                    {
                        return doc = NO_MORE_DOCS;
                    }

                    upTo = skipper.MaxDocID(0);
                    match = Match(0);
                    // level (= on a wider range of doc IDs)
                    int nextLevel = 1;
                    while (match != Match.MAYBE && nextLevel < skipper.NumLevels() && match == Match(nextLevel))
                    {
                        upTo = skipper.MaxDocID(nextLevel);
                        nextLevel++;
                    }
                }

                switch (match)
                {
                    case YES:
                        return doc = target;
                    case MAYBE:
                    case IF_DOC_HAS_VALUE:
                        if (target > innerApproximation.DocID())
                        {
                            target = innerApproximation.Advance(target);
                        }

                        if (target <= upTo)
                        {
                            return doc = target;
                        }

                        // the loop run one more iteration to advance the skipper.
                        break;
                    case NO:
                        if (upTo == DocIdSetIterator.NO_MORE_DOCS)
                        {
                            return doc = NO_MORE_DOCS;
                        }

                        target = upTo + 1;
                        break;
                    default:
                        throw new InvalidOperationException("Unknown enum constant: " + match);
                        break;
                }
            }
        }

        public override long Cost()
        {
            return innerApproximation.Cost();
        }

        private Match Match(int level)
        {
            long minValue = skipper.MinValue(level);
            long maxValue = skipper.MaxValue(level);
            if (minValue > upperValue || maxValue < lowerValue)
            {
                return Match.NO;
            }
            else if (minValue >= lowerValue && maxValue <= upperValue)
            {
                if (skipper.DocCount(level) == skipper.MaxDocID(level) - skipper.MinDocID(level) + 1)
                {
                    return Match.YES;
                }
                else
                {
                    return Match.IF_DOC_HAS_VALUE;
                }
            }
            else
            {
                return Match.MAYBE;
            }
        }
    }

    public override bool Matches()
    {
        return approximation.match switch
        {
            YES => true,
            IF_DOC_HAS_VALUE => true,
            MAYBE => innerTwoPhase.Matches(),
            NO => new InvalidOperationException("Unpositioned approximation")};
    }

    public override float MatchCost()
    {
        return innerTwoPhase.MatchCost();
    }
}