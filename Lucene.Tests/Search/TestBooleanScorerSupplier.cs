using Lucene.Index;
using static Lucene.Search.BooleanClause;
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
public class TestBooleanScorerSupplier : LuceneTestCase
{
    private class FakeWeight : Weight
    {
        internal FakeWeight() : base(MatchNoDocsQuery.INSTANCE)
        {
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return null;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return null;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    private class FakeScorer : Scorer
    {
        private readonly DocIdSetIterator it;
        internal FakeScorer(long cost)
        {
            this.it = DocIdSetIterator.All(checked((int)cost));
        }

        public override int DocID()
        {
            return it.DocID();
        }

        public override float Score()
        {
            return 1;
        }

        public override float GetMaxScore(int upTo)
        {
            return 1;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return it;
        }

        public override string ToString()
        {
            return "FakeScorer(cost=" + it.Cost() + ")";
        }
    }

    private class FakeScorerSupplier : ScorerSupplier
    {
        private readonly long cost;
        private readonly long? leadCost;
        internal bool topLevelScoringClause = false;
        internal FakeScorerSupplier(long cost)
        {
            this.cost = cost;
            this.leadCost = null;
        }

        internal FakeScorerSupplier(long cost, long leadCost)
        {
            this.cost = cost;
            this.leadCost = leadCost;
        }

        public override Scorer Get(long leadCost)
        {
            if (this.leadCost != null)
            {
                if (this.leadCost < this.cost)
                {
                    // If the expected lead cost is less than the cost, ie. another clause is leading
                    // iteration, then the exact lead cost must be provided.
                    AssertEquals(this.ToString() + " actual leadCost=" + leadCost, this.leadCost.Value, leadCost);
                }
                else
                {
                    // Otherwise the lead cost may be provided as the cost of this very clause or as
                    // long.MaxValue (typically for bulk scorers), both signaling that this clause is leading
                    // iteration.
                    AssertTrue(this.ToString() + " actual leadCost=" + leadCost, leadCost >= this.leadCost);
                }
            }

            return new FakeScorer(cost);
        }

        public override long Cost()
        {
            return cost;
        }

        public override string ToString()
        {
            return "FakeLazyScorer(cost=" + cost + ",leadCost=" + leadCost + ")";
        }

        public override void SetTopLevelScoringClause()
        {
            topLevelScoringClause = true;
        }
    }

    public virtual void TestConjunctionCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(42));
        AssertEquals(42, new BooleanScorerSupplier(null, subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).Cost());
        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(12));
        AssertEquals(12, new BooleanScorerSupplier(null, subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).Cost());
        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(20));
        AssertEquals(12, new BooleanScorerSupplier(null, subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).Cost());
    }

    public virtual void TestDisjunctionCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42));
        ScorerSupplier s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100);
        AssertEquals(42, s.Cost());
        AssertEquals(42, s[Random().NextInt(100)].GetEnumerator().Cost());
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12));
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100);
        AssertEquals(42 + 12, s.Cost());
        AssertEquals(42 + 12, s[Random().NextInt(100)].GetEnumerator().Cost());
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(20));
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100);
        AssertEquals(42 + 12 + 20, s.Cost());
        AssertEquals(42 + 12 + 20, s[Random().NextInt(100)].GetEnumerator().Cost());
    }

    public virtual void TestDisjunctionWithMinShouldMatchCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12));
        ScorerSupplier s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 1, 100);
        AssertEquals(42 + 12, s.Cost());
        AssertEquals(42 + 12, s[Random().NextInt(100)].GetEnumerator().Cost());
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(20));
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 1, 100);
        AssertEquals(42 + 12 + 20, s.Cost());
        AssertEquals(42 + 12 + 20, s[Random().NextInt(100)].GetEnumerator().Cost());
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100);
        AssertEquals(12 + 20, s.Cost());
        AssertEquals(12 + 20, s[Random().NextInt(100)].GetEnumerator().Cost());
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(30));
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 1, 100);
        AssertEquals(42 + 12 + 20 + 30, s.Cost());
        AssertEquals(42 + 12 + 20 + 30, s[Random().NextInt(100)].GetEnumerator().Cost());
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100);
        AssertEquals(12 + 20 + 30, s.Cost());
        AssertEquals(12 + 20 + 30, s[Random().NextInt(100)].GetEnumerator().Cost());
        s = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 3, 100);
        AssertEquals(12 + 20, s.Cost());
        AssertEquals(12 + 20, s[Random().NextInt(100)].GetEnumerator().Cost());
    }

    public virtual void TestDuelCost()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
            foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
            {
                subs.Put(occur, new List<ScorerSupplier>());
            }

            int numClauses = TestUtil.NextInt(Random(), 1, 10);
            int numShoulds = 0;
            int numRequired = 0;
            for (int j = 0; j < numClauses; ++j)
            {
                Lucene.Search.BooleanClause.Occur occur = RandomPicks.RandomFrom(Random(), Enum.GetValues<Occur>());
                subs[occur].Add(new FakeScorerSupplier(Random().NextInt(100)));
                if (occur == Occur.SHOULD)
                {
                    ++numShoulds;
                }
                else if (occur == Occur.FILTER || occur == Occur.MUST)
                {
                    numRequired++;
                }
            }

            ScoreMode scoreMode = RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>());
            if (scoreMode.NeedsScores() == false && numRequired > 0)
            {
                numClauses -= numShoulds;
                numShoulds = 0;
                subs[Occur.SHOULD].Clear();
            }

            if (numShoulds + numRequired == 0)
            {
                // only negative clauses, invalid
                continue;
            }

            int minShouldMatch = numShoulds == 0 ? 0 : TestUtil.NextInt(Random(), 0, numShoulds - 1);
            BooleanScorerSupplier supplier = new BooleanScorerSupplier(new FakeWeight(), subs, scoreMode, minShouldMatch, 100);
            long cost1 = supplier.Cost();
            long cost2 = supplier[long.MaxValue].GetEnumerator().Cost();
            AssertEquals("clauses=" + subs + ", minShouldMatch=" + minShouldMatch, cost1, cost2);
        }
    }

    // test the tester...
    public virtual void TestFakeScorerSupplier()
    {
        AssumeTrue("Test designed to work only with assertions enabled.", TEST_ASSERTS_ENABLED);
        FakeScorerSupplier randomAccessSupplier = new FakeScorerSupplier(TestUtil.NextInt(Random(), 31, 100), 30);
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => _ = randomAccessSupplier[70]));
        FakeScorerSupplier sequentialSupplier = new FakeScorerSupplier(Random().NextInt(70), 70);
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => _ = sequentialSupplier[30]));
    }

    public virtual void TestConjunctionLeadCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        // If the clauses are less costly than the lead cost, the min cost is the new lead cost
        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(42, 12));
        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(12, 12));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[long.MaxValue]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).BulkScorer(); // triggers assertions as a side-effect
        subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        // If the lead cost is less that the clauses' cost, then we don't modify it
        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(42, 7));
        subs[RandomPicks.RandomFrom(Random(), DummyArrays.AsList(Occur.FILTER, Occur.MUST))].Add(new FakeScorerSupplier(12, 7));
        Scorer anotherDummy = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[7]; // triggers assertions as a side-effect
    }

    public virtual void TestDisjunctionLeadCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42, 54));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12, 54));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).BulkScorer(); // triggers assertions as a side-effect
        subs[Occur.SHOULD].Clear();
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42, 20));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12, 20));
        Scorer anotherDummy = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[20]; // triggers assertions as a side-effect
    }

    public virtual void TestDisjunctionWithMinShouldMatchLeadCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        // minShouldMatch is 2 so the 2 least costly clauses will lead iteration
        // and their cost will be 30+12=42
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(50, 42));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12, 42));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(30, 42));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100).BulkScorer(); // triggers assertions as a side-effect
        subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        // If the leadCost is less than the msm cost, then it wins
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42, 20));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12, 20));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(30, 20));
        Scorer anotherDummy = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100)[20]; // triggers assertions as a side-effect
        subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42, 62));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12, 62));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(30, 62));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(20, 62));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 2, 100).BulkScorer(); // triggers assertions as a side-effect
        subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[Occur.SHOULD].Add(new FakeScorerSupplier(42, 32));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(12, 32));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(30, 32));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(20, 32));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 3, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 3, 100).BulkScorer(); // triggers assertions as a side-effect
    }

    public virtual void TestProhibitedLeadCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        // The MUST_NOT clause is called with the same lead cost as the MUST clause
        subs[Occur.MUST].Add(new FakeScorerSupplier(42, 42));
        subs[Occur.MUST_NOT].Add(new FakeScorerSupplier(30, 42));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).BulkScorer(); // triggers assertions as a side-effect
        subs[Occur.MUST].Clear();
        subs[Occur.MUST_NOT].Clear();
        subs[Occur.MUST].Add(new FakeScorerSupplier(42, 42));
        subs[Occur.MUST_NOT].Add(new FakeScorerSupplier(80, 42));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[100]; // triggers assertions as a side-effect
        subs.GetValueOrDefault(BooleanClause.Occur.MUST_NOT).Clear();
        // MUST_NOT clauses must use an unbounded lead cost for bulk scoring.
        subs.GetValueOrDefault(BooleanClause.Occur.MUST_NOT).Add(new FakeScorerSupplier(80, long.MaxValue));
        new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100).BulkScorer(); // triggers assertions as a side-effect
        subs[Occur.MUST].Clear();
        subs[Occur.MUST_NOT].Clear();
        subs[Occur.MUST].Add(new FakeScorerSupplier(42, 20));
        subs[Occur.MUST_NOT].Add(new FakeScorerSupplier(30, 20));
        Scorer yetAnotherDummy = new BooleanScorerSupplier(new FakeWeight(), subs, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), 0, 100)[20]; // triggers assertions as a side-effect
    }

    public virtual void TestMixedLeadCost()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        // The SHOULD clause is always called with the same lead cost as the MUST clause
        subs[Occur.MUST].Add(new FakeScorerSupplier(42, 42));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(30, 42));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.COMPLETE, 0, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.COMPLETE, 0, 100).BulkScorer(); // triggers assertions as a side-effect
        subs[Occur.MUST].Clear();
        subs[Occur.SHOULD].Clear();
        subs[Occur.MUST].Add(new FakeScorerSupplier(42, 42));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(80, 42));
        _ = new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.COMPLETE, 0, 100)[100]; // triggers assertions as a side-effect
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.COMPLETE, 0, 100).BulkScorer(); // triggers assertions as a side-effect
        subs[Occur.MUST].Clear();
        subs[Occur.SHOULD].Clear();
        subs[Occur.MUST].Add(new FakeScorerSupplier(42, 20));
        subs[Occur.SHOULD].Add(new FakeScorerSupplier(80, 20));
        Scorer yetAnotherDummy = new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.COMPLETE, 0, 100)[20]; // triggers assertions as a side-effect
    }

    public virtual void TestDisjunctionTopLevelScoringClause()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        FakeScorerSupplier clause1 = new FakeScorerSupplier(10, 10);
        subs[Occur.SHOULD].Add(clause1);
        FakeScorerSupplier clause2 = new FakeScorerSupplier(10, 10);
        subs[Occur.SHOULD].Add(clause2);
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100).SetTopLevelScoringClause();
        AssertFalse(clause1.topLevelScoringClause);
        AssertFalse(clause2.topLevelScoringClause);
    }

    public virtual void TestConjunctionTopLevelScoringClause()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        FakeScorerSupplier clause1 = new FakeScorerSupplier(10, 10);
        subs[Occur.MUST].Add(clause1);
        FakeScorerSupplier clause2 = new FakeScorerSupplier(10, 10);
        subs[Occur.MUST].Add(clause2);
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100).SetTopLevelScoringClause();
        AssertFalse(clause1.topLevelScoringClause);
        AssertFalse(clause2.topLevelScoringClause);
    }

    public virtual void TestFilterTopLevelScoringClause()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        FakeScorerSupplier clause1 = new FakeScorerSupplier(10, 10);
        subs[Occur.FILTER].Add(clause1);
        FakeScorerSupplier clause2 = new FakeScorerSupplier(10, 10);
        subs[Occur.FILTER].Add(clause2);
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100).SetTopLevelScoringClause();
        AssertFalse(clause1.topLevelScoringClause);
        AssertFalse(clause2.topLevelScoringClause);
    }

    public virtual void TestSingleMustScoringClause()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        FakeScorerSupplier clause1 = new FakeScorerSupplier(10, 10);
        subs[Occur.MUST].Add(clause1);
        FakeScorerSupplier clause2 = new FakeScorerSupplier(10, 10);
        subs[Occur.FILTER].Add(clause2);
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100).SetTopLevelScoringClause();
        AssertTrue(clause1.topLevelScoringClause);
        AssertFalse(clause2.topLevelScoringClause);
    }

    public virtual void TestSingleShouldScoringClause()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        FakeScorerSupplier clause1 = new FakeScorerSupplier(10, 10);
        subs[Occur.SHOULD].Add(clause1);
        FakeScorerSupplier clause2 = new FakeScorerSupplier(10, 10);
        subs[Occur.MUST_NOT].Add(clause2);
        new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100).SetTopLevelScoringClause();
        AssertTrue(clause1.topLevelScoringClause);
        AssertFalse(clause2.topLevelScoringClause);
    }

    public virtual void TestMaxScoreNonTopLevelScoringClause()
    {
        Dictionary<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>> subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        FakeScorerSupplier clause1 = new FakeScorerSupplier(10, 10);
        subs[Occur.MUST].Add(clause1);
        FakeScorerSupplier clause2 = new FakeScorerSupplier(10, 10);
        subs[Occur.MUST].Add(clause2);
        Scorer scorer = new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100)[10];
        AssertEquals(2, scorer.GetMaxScore(DocIdSetIterator.NO_MORE_DOCS), 0.0);
        subs = new EnumMap<Lucene.Search.BooleanClause.Occur, ICollection<ScorerSupplier>>(typeof(Lucene.Search.BooleanClause.Occur));
        foreach (Lucene.Search.BooleanClause.Occur occur in Enum.GetValues<Occur>())
        {
            subs.Put(occur, new List<ScorerSupplier>());
        }

        subs[Occur.SHOULD].Add(clause1);
        subs[Occur.SHOULD].Add(clause2);
        scorer = new BooleanScorerSupplier(new FakeWeight(), subs, ScoreMode.TOP_SCORES, 0, 100)[10];
        AssertEquals(2.0, scorer.GetMaxScore(DocIdSetIterator.NO_MORE_DOCS), 0.0);
    }
}