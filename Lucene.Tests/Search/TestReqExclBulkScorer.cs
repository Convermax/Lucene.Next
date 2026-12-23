using static Lucene.Tests.Search.RandomApproximationQuery;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestReqExclBulkScorer : LuceneTestCase
{
    public virtual void TestRandom()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            DoTestRandom(false);
        }
    }

    public virtual void TestRandomTwoPhase()
    {
        int iters = AtLeast(20);
        for (int iter = 0; iter < iters; ++iter)
        {
            DoTestRandom(true);
        }
    }

    public virtual void DoTestRandom(bool twoPhase)
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 1000);
        DocIdSetBuilder reqBuilder = new DocIdSetBuilder(maxDoc);
        DocIdSetBuilder exclBuilder = new DocIdSetBuilder(maxDoc);
        int numIncludedDocs = TestUtil.NextInt(Random(), 1, maxDoc);
        int numExcludedDocs = TestUtil.NextInt(Random(), 1, maxDoc);
        DocIdSetBuilder.BulkAdder reqAdder = reqBuilder.Grow(numIncludedDocs);
        for (int i = 0; i < numIncludedDocs; ++i)
        {
            reqAdder.Add(Random().NextInt(maxDoc));
        }

        DocIdSetBuilder.BulkAdder exclAdder = exclBuilder.Grow(numExcludedDocs);
        for (int i = 0; i < numExcludedDocs; ++i)
        {
            exclAdder.Add(Random().NextInt(maxDoc));
        }

        DocIdSet req = reqBuilder.Build();
        DocIdSet excl = exclBuilder.Build();
        BulkScorer reqBulkScorer = new AnonymousBulkScorer(req);
        ReqExclBulkScorer reqExcl;
        if (twoPhase)
        {
            float matchCost = Random().NextBoolean() ? 0F : 1_000_000F;
            reqExcl = new ReqExclBulkScorer(reqBulkScorer, new AnonymousRandomTwoPhaseView(matchCost, excl), maxDoc);
        }
        else
        {
            reqExcl = new ReqExclBulkScorer(reqBulkScorer, excl.GetEnumerator(), maxDoc);
        }

        FixedBitSet actualMatches = new FixedBitSet(maxDoc);
        FixedBitSet acceptedDocs = new FixedBitSet(maxDoc);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            if (Random().NextBoolean())
            {
                acceptedDocs.Set(doc);
            }
        }

        Bits acceptDocs = Random().NextBoolean() ? null : acceptedDocs.AsReadOnlyBits();
        if (Random().NextBoolean())
        {
            reqExcl.Score(new AnonymousLeafCollector(actualMatches), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        }
        else
        {
            int next = 0;
            while (next < maxDoc)
            {
                int min = next;
                int max = min + Random().NextInt(10);
                next = reqExcl.Score(new AnonymousLeafCollector1(actualMatches), acceptDocs, min, max);
                AssertTrue(next >= max);
            }
        }

        FixedBitSet expectedMatches = new FixedBitSet(maxDoc);
        expectedMatches.Or(req.GetEnumerator());
        FixedBitSet excludedSet = new FixedBitSet(maxDoc);
        excludedSet.Or(excl.GetEnumerator());
        expectedMatches.AndNot(excludedSet);
        if (acceptDocs != null)
        {
            expectedMatches.And(acceptedDocs);
        }

        AssertArrayEquals(expectedMatches.GetBits(), actualMatches.GetBits());
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        internal readonly DocIdSetIterator iterator;
        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            int doc = iterator.DocID();
            if (iterator.DocID() < min)
            {
                doc = iterator.Advance(min);
            }

            while (doc < max)
            {
                if (acceptDocs == null || acceptDocs[doc])
                {
                    collector.Collect(doc);
                }

                doc = iterator.NextDoc();
            }

            return doc;
        }

        public override long Cost()
        {
            return iterator.Cost();
        }

        private readonly DocIdSet req;
        public AnonymousBulkScorer(DocIdSet req)
        {
            this.req = req;
            iterator = req.GetEnumerator();
        }
    }

    private sealed class AnonymousRandomTwoPhaseView(float matchCost, DocIdSet excl) : RandomTwoPhaseView(Random(), excl.GetEnumerator())
    {
        public override float MatchCost()
        {
            return matchCost;
        }
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private FixedBitSet actualMatches;

        public AnonymousLeafCollector(FixedBitSet actualMatches)
        {
            this.actualMatches = actualMatches;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            actualMatches.Set(doc);
        }
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        private FixedBitSet actualMatches;

        public AnonymousLeafCollector1(FixedBitSet actualMatches)
        {
            this.actualMatches = actualMatches;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            actualMatches.Set(doc);
        }
    }

    public virtual void TestDenseScore()
    {
        int maxDoc = 10_000;
        FixedBitSet required = new FixedBitSet(maxDoc);
        FixedBitSet excluded = new FixedBitSet(maxDoc);
        FixedBitSet accepted = null;
        FixedBitSet expected = new FixedBitSet(maxDoc);

        bool hasDelete = Random().NextBoolean();
        if (hasDelete)
        {
            accepted = new FixedBitSet(maxDoc);
        }

        for (int doc = 0; doc < maxDoc; doc++)
        {
            if (doc % 3 == 1)
            {
                required.Set(doc);
            }

            if ((doc & 1) == 0)
            {
                excluded.Set(doc);
            }

            if (required.Get(doc) && excluded.Get(doc) == false)
            {
                expected.Set(doc);
            }

            if (hasDelete)
            {
                if (doc % 5 != 0)
                {
                    accepted.Set(doc);
                }
                else
                {
                    expected.Clear(doc);
                }
            }
        }

        Bits acceptDocs = hasDelete ? accepted.AsReadOnlyBits() : null;

        BitSetIterator exclusion = new BitSetIterator(excluded, excluded.Cardinality());
        ReqExclBulkScorer scorer = new ReqExclBulkScorer(new ConstantScoreBulkScorer(0F, ScoreMode.COMPLETE_NO_SCORES, new BitSetIterator(required, required.Cardinality())), exclusion, maxDoc);
        FixedBitSet actual = new FixedBitSet(maxDoc);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.Score(new AnonymousLeafCollector2(actual), acceptDocs, 0, maxDoc));

        AssertArrayEquals(expected.GetBits(), actual.GetBits());
    }

    private sealed class AnonymousLeafCollector2(FixedBitSet actual) : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            actual.Set(doc);
        }
    }

    public virtual void TestSparseScore()
    {
        int maxDoc = 10_000;
        FixedBitSet excluded = new FixedBitSet(maxDoc);
        FixedBitSet accepted = null;
        FixedBitSet expected = new FixedBitSet(maxDoc);
        expected.Set(0, maxDoc);

        excluded.Set(42);
        excluded.Set(600);

        expected.Clear(42);
        expected.Clear(600);

        bool hasDelete = Random().NextBoolean();
        if (hasDelete)
        {
            accepted = new FixedBitSet(maxDoc);
            accepted.Set(0, maxDoc);
            accepted.Clear(42);
            accepted.Clear(601);
            expected.Clear(42);
            expected.Clear(601);
        }

        BitSetIterator exclusion = new BitSetIterator(excluded, excluded.Cardinality());
        ReqExclBulkScorer scorer = new ReqExclBulkScorer(new ConstantScoreBulkScorer(0F, ScoreMode.COMPLETE_NO_SCORES, DocIdSetIterator.All(maxDoc)), exclusion, maxDoc);
        FixedBitSet collected = new FixedBitSet(maxDoc);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.Score(new AnonymousLeafCollector3(collected), accepted != null ? accepted.AsReadOnlyBits() : null, 0, maxDoc));

        AssertArrayEquals(expected.GetBits(), collected.GetBits());
    }

    private sealed class AnonymousLeafCollector3(FixedBitSet collected) : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            collected.Set(doc);
        }
    }

    public virtual void TestWindowBitsApplyMask()
    {
        ReqExclBulkScorer.WindowBits windowBits = new ReqExclBulkScorer.WindowBits();
        windowBits.Reset(100, 108, 1_000);
        windowBits.windowMask.Set(1);
        windowBits.windowMask.Set(3);
        windowBits.windowMask.Set(6);

        // intersection
        FixedBitSet target = new FixedBitSet(12);
        target.Set(0, 12);
        target.Clear(5);
        windowBits.ApplyMask(target, 98);
        FixedBitSet expected = new FixedBitSet(12);
        // 100+1-98=3
        // 100+6-98=8
        expected.Set(3);
        expected.Set(8);
        AssertArrayEquals(expected.GetBits(), target.GetBits());

        // no intersection
        target = new FixedBitSet(4);
        target.Set(0, target.Length());
        windowBits.ApplyMask(target, 96);
        AssertEquals(0, target.Cardinality());

        // no intersection
        target = new FixedBitSet(4);
        target.Set(0, target.Length());
        windowBits.ApplyMask(target, 108);
        AssertEquals(0, target.Cardinality());
    }

    public virtual void TestShouldUseWindow()
    {
        int maxDoc = 1_000_000;
        // Dense required clause with dense exclusion uses bitset only if refinement is cheap
        AssertTrue(ReqExclBulkScorer.ShouldUseWindow(maxDoc / 2, maxDoc / 2, 0F, maxDoc));
        AssertFalse(ReqExclBulkScorer.ShouldUseWindow(maxDoc / 2, maxDoc / 2, float.MaxValue, maxDoc));

        // Sparse required clause with dense, expensive exclusion should leapfrog
        AssertFalse(ReqExclBulkScorer.ShouldUseWindow(1000, maxDoc / 2, 10F, maxDoc));

        // Empty required never evaluates exclusions
        AssertFalse(ReqExclBulkScorer.ShouldUseWindow(0, 1, 0F, maxDoc));
        AssertFalse(ReqExclBulkScorer.ShouldUseWindow(1, 0, 0F, maxDoc));
    }
}