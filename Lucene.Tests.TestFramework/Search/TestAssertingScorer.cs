using Lucene.Search;
using Lucene.Tests.Util;
using System;

namespace Lucene.Tests.Search;

public class TestAssertingScorer : LuceneTestCase
{
    /// <summary>
    /// The wrapper must report the wrapped iterator's real {@link TwoPhaseIterator#docIDRunEnd()}, not
    /// the conservative default — otherwise framework-wrapped searches never exercise the
    /// bulk-collection fast paths that run ends enable.
    /// </summary>
    public virtual void TestTwoPhaseDocIDRunEndDelegates()
    {
        TwoPhaseIterator asserting = Wrap(new DelegateRunEndTwoPhase(20, (_) => 10));
        AssertEquals(0, asserting.Approximation().NextDoc());
        AssertEquals(10, asserting.DocIDRunEnd());
    }

    /// <summary>
    /// The conservative default ("no known run") must pass through unchanged too.
    /// </summary>
    public virtual void TestTwoPhaseDocIDRunEndConservativeDefault()
    {
        TwoPhaseIterator asserting = Wrap(new AllMatchesTwoPhase(20));
        AssertEquals(0, asserting.Approximation().NextDoc());
        AssertEquals(asserting.Approximation().DocID(), asserting.DocIDRunEnd());
    }

    /// <summary>
    /// A run end below the approximation's current doc ID violates the contract.
    /// </summary>
    public virtual void TestTwoPhaseDocIDRunEndBelowCurrentDocTrips()
    {
        TwoPhaseIterator asserting = Wrap(new DelegateRunEndTwoPhase(20, (tpi) => tpi.Approximation().DocID() - 1));
        AssertEquals(0, asserting.Approximation().NextDoc());
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => asserting.DocIDRunEnd());
    }

    private sealed class DelegateRunEndTwoPhase : AllMatchesTwoPhase
    {
        private readonly Func<TwoPhaseIterator, int> runEnd;

        internal DelegateRunEndTwoPhase(int maxDoc, Func<TwoPhaseIterator, int> runEnd) : base(maxDoc)
        {
            this.runEnd = runEnd;
        }

        public override int DocIDRunEnd()
        {
            return runEnd(this);
        }
    }

    private class AllMatchesTwoPhase : TwoPhaseIterator
    {
        internal AllMatchesTwoPhase(int maxDoc) : base(DocIdSetIterator.All(maxDoc))
        {
        }

        public override bool Matches()
        {
            return true;
        }

        public override float MatchCost()
        {
            return 1F;
        }
    }

    private static TwoPhaseIterator Wrap(TwoPhaseIterator tpi)
    {
        Scorer scorer = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, tpi);
        return AssertingScorer.Wrap(scorer, false, false).TwoPhaseIterator();
    }
}
