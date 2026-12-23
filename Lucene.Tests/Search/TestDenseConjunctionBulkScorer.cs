using Lucene.Tests.Search;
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
public class TestDenseConjunctionBulkScorer : LuceneTestCase
{
    public virtual void TestSameMatches()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        FixedBitSet clause3 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause1.Set(i);
            clause2.Set(i);
            clause3.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality()), new BitSetIterator(clause3, clause3.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(clause1, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality()), new BitSetIterator(clause3, clause3.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(clause1.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestApplyAcceptDocs()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        clause1.Set(0, maxDoc);
        clause2.Set(0, maxDoc);
        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            acceptDocs.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector1(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(acceptDocs, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(acceptDocs.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector1(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestEmptyIntersection()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc - 1; i += 2)
        {
            clause1.Set(i);
            clause2.Set(i + 1);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector2(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(result.ScanIsEmpty());
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(0, collector.count);
    }

    private sealed class AnonymousLeafCollector2 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector2(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestClustered()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        FixedBitSet clause3 = new FixedBitSet(maxDoc);
        clause1.Set(10000, 90000);
        clause2.Set(0, 80000);
        clause3.Set(20000, 100000);
        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality()), new BitSetIterator(clause3, clause3.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector3(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        expected.Set(20000, 80000);
        AssertArrayEquals(expected.GetBits(), result.GetBits());
        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality()), new BitSetIterator(clause3, clause3.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector3 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector3(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestSparseAfter2ndClause()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        FixedBitSet clause3 = new FixedBitSet(maxDoc);
        // 13 and 17 are primes, so their only intersection is on multiples of both 13 and 17
        // Likewise, 19 is prime, so the only intersection of the conjunction is on multiples of 13, 17
        // and 19
        for (int i = 0; i < maxDoc; i += 13)
        {
            clause1.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 17)
        {
            clause2.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 19)
        {
            clause3.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality()), new BitSetIterator(clause3, clause3.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector4(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 13 * 17 * 19)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality()), new BitSetIterator(clause3, clause3.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector4 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector4(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMatchAllNoLiveDocs()
    {
        int maxDoc = 100000;
        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(DocIdSetIterator.All(maxDoc)), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector5(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        result.Flip(0, maxDoc);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, result.NextSetBit(0));
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(DocIdSetIterator.All(maxDoc)), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(maxDoc, collector.count);
    }

    private sealed class AnonymousLeafCollector5 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector5(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMatchAllWithLiveDocs()
    {
        int maxDoc = 100000;
        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(DocIdSetIterator.All(maxDoc)), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        acceptDocs.Set(10000, 20000);
        for (int i = 30000; i < maxDoc; i += 3)
        {
            acceptDocs.Set(i);
        }

        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector6(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(acceptDocs, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(DocIdSetIterator.All(maxDoc)), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(acceptDocs.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector6 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector6(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestOneClauseNoLiveDocs()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause1.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector7(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(clause1, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(clause1.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector7 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector7(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestOneClauseWithLiveDocs()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause1.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        acceptDocs.Set(10000, 20000);
        for (int i = 30000; i < maxDoc; i += 3)
        {
            acceptDocs.Set(i);
        }

        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector8(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        expected.Or(acceptDocs);
        expected.And(clause1);
        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector8 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector8(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestStopOnMinCompetitiveScore()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause1.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 5)
        {
            clause2.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, clause1.ApproximateCardinality()), new BitSetIterator(clause2, clause2.ApproximateCardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector9(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
    }

    private sealed class AnonymousLeafCollector9 : LeafCollector
    {
        private readonly FixedBitSet result;
        private Scorable scorable;
        public AnonymousLeafCollector9(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
            this.scorable = scorer;
        }

        public void Collect(int doc)
        {
            result.Set(doc);
            if (doc == 50000)
            {
                scorable.SetMinCompetitiveScore(float.Epsilon);
            }

            // It should never go above the doc when setMinCompetitiveScore was called, plus the
            // window size
            AssertTrue(doc < 50000 + DenseConjunctionBulkScorer.WINDOW_SIZE);
        }
    }

    /// <summary>
    /// A two-phase clause that reports a real {@link TwoPhaseIterator#docIDRunEnd() run} — as {@link
    /// DocValuesRangeIterator}'s block iterator does for fully-matching YES blocks — must be collected
    /// via {@link LeafCollector#collectRange}, never materialized into a bit set or visited per-doc.
    /// This guards the collectRange fast path for doc-values ranges: the two-phase unification routes
    /// ranges through this scorer as two-phase clauses, so the run has to survive {@code
    /// DisiWrapper#docIDRunEnd()} delegating to the two-phase. The existing two-phase tests use {@code
    /// RandomTwoPhaseView}, whose approximation reports no run, so they exercise only the bit-set
    /// path.
    /// </summary>
    public virtual void TestTwoPhaseRunCollectedAsRange()
    {
        int maxDoc = 100000;
        TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator(DocIdSetIterator.Range(10000, 60000));
        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), Collections.SingletonList(twoPhase), maxDoc, 0F);
        int[] collectedViaRange = new[]
        {
            0
        };
        scorer.Score(new AnonymousLeafCollector10(collectedViaRange), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(50000, collectedViaRange[0]);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public AnonymousTwoPhaseIterator(DocIdSetIterator approximation) : base(approximation)
        {
        }

        public override bool Matches()
        {
            // every doc in the run matches, like a YES block
            return true;
        }

        public override float MatchCost()
        {
            return 1F;
        }

        public override int DocIDRunEnd()
        {
            return Approximation().DocIDRunEnd();
        }
    }

    private sealed class AnonymousLeafCollector10 : LeafCollector
    {
        private readonly int[] collectedViaRange;
        public AnonymousLeafCollector10(int[] collectedViaRange)
        {
            this.collectedViaRange = collectedViaRange;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            Fail("a fully-matching run must be collected via collectRange, not per-doc");
        }

        public void Collect(DocIdStream stream)
        {
            Fail("a fully-matching run must be collected via collectRange, not as a bit-set stream");
        }

        public void CollectRange(int min, int max)
        {
            AssertTrue(min >= 10000);
            AssertTrue(max <= 60000);
            collectedViaRange[0] += max - min;
        }
    }

    /// <summary>
    /// A two-phase clause that relies on the default {@link TwoPhaseIterator#docIDRunEnd()} — which
    /// reports no matching run, because the current approximation doc is only a candidate until {@link
    /// TwoPhaseIterator#matches()} confirms it — must produce the same matches however the doc space
    /// is split into scoring windows. That partition invariance is what intra-segment search
    /// concurrency relies on: a segment scored in one pass and the same segment scored as adjacent
    /// sub-ranges must agree. A per-doc (width-1) partition is the strongest such split and forces
    /// every window to go through {@link TwoPhaseIterator#matches()} confirmation rather than the
    /// {@link LeafCollector#collectRange} fast path, which must never collect an unconfirmed doc.
    /// </summary>
    public virtual void TestTwoPhaseDefaultRunEndIsPartitionInvariant()
    {
        int maxDoc = 5_000;
        // The approximation is positioned on every doc; matches() confirms a non-trivial subset.
        IntPredicate matching = doc => doc % 3 != 0;

        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            if (matching.Test(doc))
            {
                expected.Set(doc);
            }
        }

        // Whole range in one pass.
        FixedBitSet singlePass = new FixedBitSet(maxDoc);
        NewTwoPhaseScorer(maxDoc, matching).Score(CollectInto(singlePass), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected, singlePass);

        // Same range as adjacent width-1 windows must collect exactly the same docs.
        FixedBitSet perDoc = new FixedBitSet(maxDoc);
        BulkScorer scorer = NewTwoPhaseScorer(maxDoc, matching);
        LeafCollector collector = CollectInto(perDoc);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            scorer.Score(collector, null, doc, doc + 1);
        }

        AssertEquals(expected, perDoc);
    }

    /// <summary>
    /// A single dense two-phase clause using the default (unoverridden) {@code docIDRunEnd()}.
    /// </summary>
    private static BulkScorer NewTwoPhaseScorer(int maxDoc, IntPredicate matching)
    {
        TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator3(matching, maxDoc);
        return new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), Collections.SingletonList(twoPhase), maxDoc, 0F);
    }

    private sealed class AnonymousTwoPhaseIterator3(IntPredicate matching, int maxDoc) : TwoPhaseIterator(DocIdSetIterator.All(maxDoc))
    {
        public override bool Matches()
        {
            return matching.Test(Approximation().DocID());
        }

        public override float MatchCost()
        {
            return 1F;
        }
    }

    /// <summary>
    /// A collector that records every collected doc, whichever collection path delivers it.
    /// </summary>
    private static LeafCollector CollectInto(FixedBitSet bitSet)
    {
        return new AnonymousLeafCollector23(bitSet);
    }

    private sealed class AnonymousLeafCollector23(FixedBitSet bitSet) : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            bitSet.Set(doc);
        }

        public void Collect(DocIdStream stream)
        {
            stream.ForEach(bitSet.Set);
        }
    }

    private class CountingLeafCollector : LeafCollector
    {
        internal int count;
        public virtual void SetScorer(Scorable scorer)
        {
        }

        public virtual void Collect(int doc)
        {
            count++;
        }

        public virtual void Collect(DocIdStream stream)
        {
            count += stream.Count();
        }
    }

    public virtual void TestRangeIntersection()
    {
        int maxDoc = 100000;
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 60000);
        DocIdSetIterator clause2 = DocIdSetIterator.Range(30000, 80000);
        IList<DocIdSetIterator> clauses = DummyArrays.AsList(clause1, clause2);
        Collections.Shuffle(clauses, Random());
        BulkScorer scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // Matches are collected as a single DocIdStream
        scorer.Score(new AnonymousLeafCollector11(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        clause1 = DocIdSetIterator.Range(10000, 60000);
        clause2 = DocIdSetIterator.Range(30000, 80000);
        clauses = DummyArrays.AsList(clause1, clause2);
        Collections.Shuffle(clauses, Random());
        scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(30000, collector.count);
    }

    private sealed class AnonymousLeafCollector11 : LeafCollector
    {
        private bool called = false;
        private int expected = 30000;
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            Fail();
        }

        public void Collect(DocIdStream stream)
        {
            AssertFalse(called);
            called = true;
            stream.ForEach(((doc) =>
            {
                AssertEquals(expected++, doc);
            }));
        }

        public void Finish()
        {
            AssertEquals(60001, expected);
        }
    }

    public virtual void TestRangeIntersectionWithLiveDocs()
    {
        int maxDoc = 100000;
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 60000);
        DocIdSetIterator clause2 = DocIdSetIterator.Range(30000, 80000);
        IList<DocIdSetIterator> clauses = DummyArrays.AsList(clause1, clause2);
        Collections.Shuffle(clauses, Random());
        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            acceptDocs.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector12(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 30000; i < 60000; i += 2)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        clause1 = DocIdSetIterator.Range(10000, 60000);
        clause2 = DocIdSetIterator.Range(30000, 80000);
        clauses = DummyArrays.AsList(clause1, clause2);
        Collections.Shuffle(clauses, Random());
        scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector12 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector12(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMixedRangeIntersection()
    {
        int maxDoc = 80000;
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause2.Set(i);
        }

        DocIdSetIterator rangeIterator = new AnonymousFilterDocIdSetIterator(DocIdSetIterator.Range(10000, 50000));
        IList<DocIdSetIterator> clauses = DummyArrays.AsList<DocIdSetIterator>(rangeIterator, new BitSetIterator(clause2, 40000));
        Collections.Shuffle(clauses, Random());
        BulkScorer scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector13(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 10000; i < 50000; i += 2)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        clauses = DummyArrays.AsList<DocIdSetIterator>(DocIdSetIterator.Range(10000, 50000), new BitSetIterator(clause2, 40000));
        Collections.Shuffle(clauses, Random());
        scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
    {
        public AnonymousFilterDocIdSetIterator(DocIdSetIterator @in) : base(@in)
        {
        }

        public override int DocIDRunEnd()
        {
            return @in.DocIDRunEnd();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            Fail("intoBitSet should not be called if scoring windows get aligned with #docIDRunEnd");
        }
    }

    private sealed class AnonymousLeafCollector13 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector13(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMixedRangeIntersectionWithLiveDocs()
    {
        int maxDoc = 100000;
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 3)
        {
            clause2.Set(i);
        }

        IList<DocIdSetIterator> clauses = DummyArrays.AsList<DocIdSetIterator>(DocIdSetIterator.Range(10000, 60000), new BitSetIterator(clause2, 50000));
        Collections.Shuffle(clauses, Random());
        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            acceptDocs.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector14(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 10002; i < 60000; i += 6)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        clauses = DummyArrays.AsList<DocIdSetIterator>(DocIdSetIterator.Range(10000, 60000), new BitSetIterator(clause2, 50000));
        Collections.Shuffle(clauses, Random());
        scorer = new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector14 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector14(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestTwoPhaseIterators()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        FixedBitSet clause3 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 3)
        {
            clause1.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 5)
        {
            clause2.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 7)
        {
            clause3.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), new BitSetIterator(clause1, clause1.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause2, clause2.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause3, clause3.ApproximateCardinality()))), maxDoc, 0F);
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector15(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 3 * 5 * 7)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), new BitSetIterator(clause1, clause1.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause2, clause2.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause3, clause3.ApproximateCardinality()))), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector15 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector15(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestTwoPhaseIteratorsWithLiveDocs()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 3)
        {
            clause1.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 5)
        {
            clause2.Set(i);
        }

        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            acceptDocs.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), new BitSetIterator(clause1, clause1.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause2, clause2.ApproximateCardinality()))), maxDoc, 0F);
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector16(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2 * 3 * 5)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), new BitSetIterator(clause1, clause1.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause2, clause2.ApproximateCardinality()))), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector16 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector16(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMixedTwoPhaseIterators()
    {
        int maxDoc = 100000;
        FixedBitSet clause1 = new FixedBitSet(maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        FixedBitSet clause3 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 3)
        {
            clause1.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 5)
        {
            clause2.Set(i);
        }

        for (int i = 0; i < maxDoc; i += 7)
        {
            clause3.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause2, clause2.ApproximateCardinality())), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), new BitSetIterator(clause1, clause1.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause3, clause3.ApproximateCardinality()))), maxDoc, 0F);
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector17(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 3 * 5 * 7)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause2, clause2.ApproximateCardinality())), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), new BitSetIterator(clause1, clause1.ApproximateCardinality())), new RandomTwoPhaseView(Random(), new BitSetIterator(clause3, clause3.ApproximateCardinality()))), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector17 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector17(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestTwoPhaseRangeIntersection()
    {
        int maxDoc = 100000;
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 60000);
        DocIdSetIterator clause2 = DocIdSetIterator.Range(30000, 80000);
        DocIdSetIterator clause3 = DocIdSetIterator.Range(20000, 70000);
        IList<TwoPhaseIterator> clauses = DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause1), new RandomTwoPhaseView(Random(), clause2), new RandomTwoPhaseView(Random(), clause3));
        Collections.Shuffle(clauses, Random());
        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), clauses, maxDoc, 0F);
        // Matches arrive in order, as ranges and/or bit-set windows.
        scorer.Score(new AnonymousLeafCollector18(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        clause1 = DocIdSetIterator.Range(10000, 60000);
        clause2 = DocIdSetIterator.Range(30000, 80000);
        clause3 = DocIdSetIterator.Range(20000, 70000);
        clauses = DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause1), new RandomTwoPhaseView(Random(), clause2), new RandomTwoPhaseView(Random(), clause3));
        Collections.Shuffle(clauses, Random());
        scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), clauses, maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(30000, collector.count);
    }

    private sealed class AnonymousLeafCollector18 : LeafCollector
    {
        private int expected = 30000;
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            AssertEquals(expected++, doc);
        }

        public void Collect(DocIdStream stream)
        {
            stream.ForEach(((doc) =>
            {
                AssertEquals(expected++, doc);
            }));
        }

        public void Finish()
        {
            AssertEquals(60001, expected);
        }
    }

    /// <summary>
    /// When two two-phase clauses tie on approximation cost, the scorer must still confirm the clause
    /// with the cheaper {@link TwoPhaseIterator#matchCost()} first, so that it thins out candidates
    /// before the more expensive confirmation runs. The clauses are passed to the constructor with the
    /// expensive one first, so any observed ordering comes purely from the {@code matchCost}
    /// tie-break.
    /// </summary>
    public virtual void TestTwoPhaseIteratorsOrderedByMatchCost()
    {
        int maxDoc = 100_000;

        // A plain (non-two-phase) leading clause that matches every other doc.
        FixedBitSet leadMatches = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            leadMatches.Set(i);
        }

        DocIdSetIterator lead = new BitSetIterator(leadMatches, leadMatches.ApproximateCardinality());

        int[] cheapCalls = new[] { 0 };
        int[] expensiveCalls = new[] { 0 };

        // Cheap to confirm, and selective: only matches 1 in 8 candidates.
        TwoPhaseIterator cheap = new AnonymousTwoPhaseIterator1(cheapCalls, maxDoc);
        // Expensive to confirm, and matches everything it's asked about.
        TwoPhaseIterator expensive = new AnonymousTwoPhaseIterator2(expensiveCalls, maxDoc);

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(lead), DummyArrays.AsList(expensive, cheap), maxDoc, 0F);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector22(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);

        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 8)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);

        // The cheap clause runs first and thins out the candidate set, so the expensive clause -- even
        // though it matches every candidate it's asked about -- gets confirmed less often. Without the
        // matchCost tie-break, both clauses tie on approximation cost and the expensive one would be
        // confirmed just as often as the cheap one.
        AssertTrue("expensive matchCost clause should be confirmed less often than the cheap one: cheap=" + cheapCalls[0] + " expensive=" + expensiveCalls[0], expensiveCalls[0] < cheapCalls[0]);
    }

    private sealed class AnonymousTwoPhaseIterator1(int[] cheapCalls, int maxDoc) : TwoPhaseIterator(DocIdSetIterator.All(maxDoc))
    {
        public override bool Matches()
        {
            cheapCalls[0]++;
            return Approximation().DocID() % 8 == 0;
        }

        public override float MatchCost()
        {
            return 1F;
        }
    }

    private sealed class AnonymousTwoPhaseIterator2(int[] expensiveCalls, int maxDoc) : TwoPhaseIterator(DocIdSetIterator.All(maxDoc))
    {
        public override bool Matches()
        {
            expensiveCalls[0]++;
            return true;
        }

        public override float MatchCost()
        {
            return 1000F;
        }
    }

    private sealed class AnonymousLeafCollector22(FixedBitSet result) : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMixedTwoPhaseRangeIntersection()
    {
        int maxDoc = 100000;
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 60000);
        DocIdSetIterator clause2 = DocIdSetIterator.Range(30000, 80000);
        DocIdSetIterator clause3 = DocIdSetIterator.Range(20000, 70000);
        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(clause1), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause2), new RandomTwoPhaseView(Random(), clause3)), maxDoc, 0F);
        // Matches arrive in order, as ranges and/or bit-set windows.
        scorer.Score(new AnonymousLeafCollector19(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        clause1 = DocIdSetIterator.Range(10000, 60000);
        clause2 = DocIdSetIterator.Range(30000, 80000);
        clause3 = DocIdSetIterator.Range(20000, 70000);
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList(clause1), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause2), new RandomTwoPhaseView(Random(), clause3)), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(30000, collector.count);
    }

    private sealed class AnonymousLeafCollector19 : LeafCollector
    {
        private int expected = 30000;
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            AssertEquals(expected++, doc);
        }

        public void Collect(DocIdStream stream)
        {
            stream.ForEach(((doc) =>
            {
                AssertEquals(expected++, doc);
            }));
        }

        public void Finish()
        {
            AssertEquals(60001, expected);
        }
    }

    public virtual void TestMixedRangeIntersectionTwoPhase1()
    {
        int maxDoc = 100000;
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 60000);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause2.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause2, clause2.Cardinality())), Collections.SingletonList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause1)), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector20(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 10000; i < 60000; i += 2)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        clause1 = DocIdSetIterator.Range(10000, 60000);
        scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause2, clause2.Cardinality())), Collections.SingletonList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause1)), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector20 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector20(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestMixedRangeIntersectionTwoPhase2()
    {
        int maxDoc = 100000;
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 60000);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause2.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause1), new RandomTwoPhaseView(Random(), new BitSetIterator(clause2, clause2.Cardinality()))), maxDoc, 0F);
        // AssertingBulkScorer randomly splits the scored range into smaller ranges
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector21(result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 10000; i < 60000; i += 2)
        {
            expected.Set(i);
        }

        AssertEquals(expected, result);
        // Now exercise DocIdStream.count()
        clause1 = DocIdSetIterator.Range(10000, 60000);
        scorer = new DenseConjunctionBulkScorer(Collections.EmptyList<DocIdSetIterator>(), DummyArrays.AsList<TwoPhaseIterator>(new RandomTwoPhaseView(Random(), clause1), new RandomTwoPhaseView(Random(), new BitSetIterator(clause2, clause2.Cardinality()))), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(expected.Cardinality(), collector.count);
    }

    private sealed class AnonymousLeafCollector21 : LeafCollector
    {
        private readonly FixedBitSet result;
        public AnonymousLeafCollector21(FixedBitSet result)
        {
            this.result = result;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }
    }

    public virtual void TestLongRunWithLiveDocsIsScannedOnce()
    {
        int maxDoc = 1 << 20;
        ScanCountingBitSet clause = new ScanCountingBitSet(maxDoc);
        clause.@in.Set(0, maxDoc);
        FixedBitSet acceptDocs = new FixedBitSet(maxDoc);
        acceptDocs.Set(0, maxDoc);
        acceptDocs.Clear(maxDoc / 2);
        BulkScorer scorer = new DenseConjunctionBulkScorer(Collections.SingletonList<DocIdSetIterator>(new BitSetIterator(clause, maxDoc)), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(maxDoc - 1, collector.count);
        // Windows are WINDOW_SIZE docs because of deleted docs, the run must not be rescanned for
        // every window.
        AssertTrue("scanned " + clause.scannedBits + " bits", clause.scannedBits <= 2L * maxDoc);
    }

    public virtual void TestLongRunWithSparseClauseIsScannedOnce()
    {
        int maxDoc = 1 << 20;
        ScanCountingBitSet clause1 = new ScanCountingBitSet(maxDoc);
        clause1.@in.Set(0, maxDoc);
        FixedBitSet clause2 = new FixedBitSet(maxDoc);
        for (int i = 0; i < maxDoc; i += 2)
        {
            clause2.Set(i);
        }

        BulkScorer scorer = new DenseConjunctionBulkScorer(DummyArrays.AsList<DocIdSetIterator>(new BitSetIterator(clause1, maxDoc), new BitSetIterator(clause2, clause2.Cardinality())), Collections.EmptyList<TwoPhaseIterator>(), maxDoc, 0F);
        CountingLeafCollector collector = new CountingLeafCollector();
        scorer.Score(collector, null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(maxDoc / 2, collector.count);
        // Windows are WINDOW_SIZE docs because clause2 has no long runs, the run of clause1 must not
        // be rescanned for every window.
        AssertTrue("scanned " + clause1.scannedBits + " bits", clause1.scannedBits <= 2L * maxDoc);
    }

    /// <summary>
    /// A {@link BitSet} that counts how many bits {@link #nextClearBit(int, int)} scans.
    /// </summary>
    private class ScanCountingBitSet : Lucene.Util.BitSet
    {
        internal readonly FixedBitSet @in;
        internal long scannedBits;

        internal ScanCountingBitSet(int length)
        {
            @in = new FixedBitSet(length);
        }

        public override int NextClearBit(int start, int upperBound)
        {
            int res = @in.NextClearBit(start, upperBound);
            scannedBits += (res == DocIdSetIterator.NO_MORE_DOCS ? upperBound : res + 1) - start;
            return res;
        }

        public override void Set(int i)
        {
            @in.Set(i);
        }

        public override bool GetAndSet(int i)
        {
            return @in.GetAndSet(i);
        }

        public override void Clear(int i)
        {
            @in.Clear(i);
        }

        public override void Clear(int startIndex, int endIndex)
        {
            @in.Clear(startIndex, endIndex);
        }

        public override int Cardinality()
        {
            return @in.Cardinality();
        }

        public override int ApproximateCardinality()
        {
            return @in.ApproximateCardinality();
        }

        public override int PrevSetBit(int index)
        {
            return @in.PrevSetBit(index);
        }

        public override int NextSetBit(int start, int end)
        {
            return @in.NextSetBit(start, end);
        }

        public override bool Get(int index)
        {
            return @in.Get(index);
        }

        public override int Length()
        {
            return @in.Length();
        }

        public override long RamBytesUsed()
        {
            return @in.RamBytesUsed();
        }
    }
}