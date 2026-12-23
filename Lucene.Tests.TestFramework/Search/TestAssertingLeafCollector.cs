using Lucene.Search;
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

namespace Lucene.Tests.Search;
public class TestAssertingLeafCollector : LuceneTestCase
{
    public virtual void TestScoreRejectedDuringDocIdStreamCollection()
    {
        AssertingLeafCollector collector = new AssertingLeafCollector(ScoreCallingCollector(), 0, 10);
        collector.SetScorer(new ConstantScoreScorer(1F, ScoreMode.COMPLETE, DocIdSetIterator.All(10)));
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => collector.Collect(SingletonStream(1))));
        }
        else
        {
            collector.Collect(SingletonStream(1));
        }
    }

    public virtual void TestScoreRejectedDuringRangeCollection()
    {
        AssertingLeafCollector collector = new AssertingLeafCollector(ScoreCallingCollector(), 0, 10);
        collector.SetScorer(new ConstantScoreScorer(1F, ScoreMode.COMPLETE, DocIdSetIterator.All(10)));
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => collector.CollectRange(1, 3)));
        }
        else
        {
            collector.CollectRange(1, 3);
        }
    }

    public virtual void TestScoreAllowedDuringRangeCollectionWithNonScorer()
    {
        AssertingLeafCollector collector = new AssertingLeafCollector(ScoreCallingCollector(), 0, 10);
        collector.SetScorer(Scorable());
        collector.CollectRange(1, 3);
    }

    private static Scorable Scorable()
    {
        return new AnonymousScorable();
    }

    private sealed class AnonymousScorable : Scorable
    {
        public override float Score()
        {
            return 1F;
        }
    }

    private static LeafCollector ScoreCallingCollector()
    {
        return new AnonymousLeafCollector();
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            scorer.Score();
        }

        public void Collect(DocIdStream stream)
        {
            scorer.Score();
        }

        public void CollectRange(int min, int max)
        {
            scorer.Score();
        }
    }

    private static DocIdStream SingletonStream(int doc)
    {
        return new AnonymousDocIdStream(doc);
    }

    private sealed class AnonymousDocIdStream : DocIdStream
    {
        private bool consumed;
        public override void ForEach(int upTo, IOIntConsumer consumer)
        {
            if (consumed == false && doc < upTo)
            {
                consumed = true;
                consumer(doc);
            }
        }

        public override int Count(int upTo)
        {
            if (consumed || doc >= upTo)
            {
                return 0;
            }

            consumed = true;
            return 1;
        }

        public override int IntoArray(int upTo, int[] array)
        {
            if (Asserts.Enabled && !(array.Length > 0))
                throw new InvalidOperationException("array.length>0");
            if (consumed || doc >= upTo)
            {
                return 0;
            }

            consumed = true;
            array[0] = doc;
            return 1;
        }

        public override bool MayHaveRemaining()
        {
            return consumed == false;
        }

        private readonly int doc;
        public AnonymousDocIdStream(int doc)
        {
            this.doc = doc;
        }
    }
}