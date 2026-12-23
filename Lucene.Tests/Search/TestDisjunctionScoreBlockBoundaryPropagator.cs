using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestDisjunctionScoreBlockBoundaryPropagator : LuceneTestCase
{
    private class FakeScorer : Scorer
    {
        internal readonly int boundary;
        internal readonly float maxScore;
        internal FakeScorer(int boundary, float maxScore)
        {
            this.boundary = boundary;
            this.maxScore = maxScore;
        }

        public override int DocID()
        {
            return 0;
        }

        public override float Score()
        {
            throw new NotSupportedException();
        }

        public override DocIdSetIterator GetEnumerator()
        {
            throw new NotSupportedException();
        }

        public override void SetMinCompetitiveScore(float minCompetitiveScore)
        {
        }

        public override float GetMaxScore(int upTo)
        {
            return maxScore;
        }

        public override int AdvanceShallow(int target)
        {
            if (Asserts.Enabled && !(target <= boundary))
                throw new InvalidOperationException("target<=boundary");
            return boundary;
        }
    }

    public virtual void TestBasics()
    {
        Scorer scorer1 = new FakeScorer(20, 0.5F);
        Scorer scorer2 = new FakeScorer(50, 1.5F);
        Scorer scorer3 = new FakeScorer(30, 2F);
        Scorer scorer4 = new FakeScorer(80, 3F);
        IList<Scorer> scorers = DummyArrays.AsList(scorer1, scorer2, scorer3, scorer4);
        Collections.Shuffle(scorers, Random());
        DisjunctionScoreBlockBoundaryPropagator propagator = new DisjunctionScoreBlockBoundaryPropagator(scorers);
        AssertEquals(20, propagator.AdvanceShallow(0));
        propagator.SetMinCompetitiveScore(0.2F);
        AssertEquals(20, propagator.AdvanceShallow(0));
        propagator.SetMinCompetitiveScore(0.7F);
        AssertEquals(30, propagator.AdvanceShallow(0));
        propagator.SetMinCompetitiveScore(1.2F);
        AssertEquals(30, propagator.AdvanceShallow(0));
        propagator.SetMinCompetitiveScore(1.7F);
        AssertEquals(30, propagator.AdvanceShallow(0));
        propagator.SetMinCompetitiveScore(2.2F);
        AssertEquals(80, propagator.AdvanceShallow(0));
        propagator.SetMinCompetitiveScore(5F);
        AssertEquals(80, propagator.AdvanceShallow(0));
    }
}