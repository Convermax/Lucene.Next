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
public class TestCachingCollector : LuceneTestCase
{
    // 1 byte out of MB
    private static readonly double ONE_BYTE = 1.0 / (1024 * 1024);
    private class MockScorable : Scorable
    {
        public override float Score()
        {
            return 0;
        }
    }

    private class NoOpCollector : SimpleCollector
    {
        public override void Collect(int doc)
        {
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    public virtual void TestBasic()
    {
        foreach (bool cacheScores in new bool[]
        {
            false,
            true
        }

        )
        {
            CachingCollector cc = CachingCollector.Create(new NoOpCollector(), cacheScores, 1.0);
            LeafCollector acc = cc.GetLeafCollector(null);
            acc.SetScorer(new MockScorable());
            // collect 1000 docs
            for (int i = 0; i < 1000; i++)
            {
                acc.Collect(i);
            }

            acc.Finish();
            // now replay them
            cc.Replay(new AnonymousSimpleCollector());
        }
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        internal int prevDocID = -1;
        public override void Collect(int doc)
        {
            AssertEquals(prevDocID + 1, doc);
            prevDocID = doc;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    public virtual void TestIllegalStateOnReplay()
    {
        CachingCollector cc = CachingCollector.Create(new NoOpCollector(), true, 50 * ONE_BYTE);
        LeafCollector acc = cc.GetLeafCollector(null);
        acc.SetScorer(new MockScorable());
        // collect 130 docs, this should be enough for triggering cache abort.
        for (int i = 0; i < 130; i++)
        {
            acc.Collect(i);
        }

        AssertFalse("CachingCollector should not be cached due to low memory limit", cc.IsCached());
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            cc.Replay(new NoOpCollector());
        }));
    }

    public virtual void TestCachedArraysAllocation()
    {
        // tests the cached arrays allocation -- if the 'nextLength' was too high,
        // caching would terminate even if a smaller length would suffice.
        // set RAM limit enough for 150 docs + random(10000)
        int numDocs = Random().NextInt(10000) + 150;
        foreach (bool cacheScores in new bool[]
        {
            false,
            true
        }

        )
        {
            int bytesPerDoc = cacheScores ? 8 : 4;
            CachingCollector cc = CachingCollector.Create(new NoOpCollector(), cacheScores, bytesPerDoc * ONE_BYTE * numDocs);
            LeafCollector acc = cc.GetLeafCollector(null);
            acc.SetScorer(new MockScorable());
            for (int i = 0; i < numDocs; i++)
                acc.Collect(i);
            AssertTrue(cc.IsCached());
            // The 151's document should terminate caching
            acc.Collect(numDocs);
            AssertFalse(cc.IsCached());
        }
    }

    public virtual void TestNoWrappedCollector()
    {
        foreach (bool cacheScores in new bool[]
        {
            false,
            true
        }

        )
        {
            // create w/ null wrapped collector, and test that the methods work
            CachingCollector cc = CachingCollector.Create(cacheScores, 50 * ONE_BYTE);
            LeafCollector acc = cc.GetLeafCollector(null);
            acc.SetScorer(new MockScorable());
            acc.Collect(0);
            AssertTrue(cc.IsCached());
            acc.Finish();
            cc.Replay(new NoOpCollector());
        }
    }
}