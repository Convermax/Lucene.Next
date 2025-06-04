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
        int iters = AtLeast(10);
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
            reqExcl = new ReqExclBulkScorer(reqBulkScorer, new RandomTwoPhaseView(Random(), excl.GetEnumerator()));
        }
        else
        {
            reqExcl = new ReqExclBulkScorer(reqBulkScorer, excl.GetEnumerator());
        }

        FixedBitSet actualMatches = new FixedBitSet(maxDoc);
        if (Random().NextBoolean())
        {
            reqExcl.Score(new AnonymousLeafCollector(actualMatches), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        }
        else
        {
            int next = 0;
            while (next < maxDoc)
            {
                int min = next;
                int max = min + Random().NextInt(10);
                next = reqExcl.Score(new AnonymousLeafCollector1(actualMatches), null, min, max);
                AssertTrue(next >= max);
            }
        }

        FixedBitSet expectedMatches = new FixedBitSet(maxDoc);
        expectedMatches.Or(req.GetEnumerator());
        FixedBitSet excludedSet = new FixedBitSet(maxDoc);
        excludedSet.Or(excl.GetEnumerator());
        expectedMatches.AndNot(excludedSet);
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
}