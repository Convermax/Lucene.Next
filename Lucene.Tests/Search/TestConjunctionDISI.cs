using static Lucene.Search.DocIdSetIterator;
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
public class TestConjunctionDISI : LuceneTestCase
{
    private static TwoPhaseIterator Approximation(DocIdSetIterator iterator, FixedBitSet confirmed)
    {
        DocIdSetIterator approximation;
        if (Random().NextBoolean())
        {
            approximation = AnonymizeIterator(iterator);
        }
        else
        {
            approximation = iterator;
        }

        return new AnonymousTwoPhaseIterator(approximation, confirmed);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return confirmed[approximation.DocID()];
        }

        public override float MatchCost()
        {
            // #operations in FixedBitSet#get()
            return 5;
        }

        private readonly Lucene.Search.DocIdSetIterator approximation;
        private readonly FixedBitSet confirmed;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, FixedBitSet confirmed) : base(approximation)
        {
            this.approximation = approximation;
            this.confirmed = confirmed;
        }
    }

    /// <summary>
    /// Return an anonym class so that ConjunctionDISI cannot optimize it like it does eg. for
    /// BitSetIterators.
    /// </summary>
    private static DocIdSetIterator AnonymizeIterator(DocIdSetIterator it)
    {
        return new AnonymousDocIdSetIterator(it);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        public override int NextDoc()
        {
            return it.NextDoc();
        }

        public override int DocID()
        {
            return it.DocID();
        }

        public override long Cost()
        {
            return it.DocID();
        }

        public override int Advance(int target)
        {
            return it.Advance(target);
        }

        private readonly DocIdSetIterator it;
        public AnonymousDocIdSetIterator(DocIdSetIterator it)
        {
            this.it = it;
        }
    }

    private static Scorer Scorer(TwoPhaseIterator twoPhaseIterator)
    {
        return Scorer(TwoPhaseIterator.AsDocIdSetIterator(twoPhaseIterator), twoPhaseIterator);
    }

    /// <summary>
    /// Create a {@link Scorer} that wraps the given {@link DocIdSetIterator}. It also accepts a {@link
    /// TwoPhaseIterator} view, which is exposed in {@link Scorer#twoPhaseIterator()}. When the
    /// two-phase view is not null, then {@link DocIdSetIterator#nextDoc()} and {@link
    /// DocIdSetIterator#advance(int)} will raise an exception in order to make sure that {@link
    /// ConjunctionDISI} takes advantage of the {@link TwoPhaseIterator} view.
    /// </summary>
    private static Scorer Scorer(DocIdSetIterator it, TwoPhaseIterator twoPhaseIterator)
    {
        return new AnonymousScorer(twoPhaseIterator, it);
    }

    private sealed class AnonymousDocIdSetIterator1 : DocIdSetIterator
    {
        private TwoPhaseIterator twoPhaseIterator;
        private DocIdSetIterator it;

        public AnonymousDocIdSetIterator1(TwoPhaseIterator twoPhaseIterator, DocIdSetIterator it)
        {
            this.twoPhaseIterator = twoPhaseIterator;
            this.it = it;
        }

        public override int DocID()
        {
            return it.DocID();
        }

        public override int NextDoc()
        {
            if (twoPhaseIterator != null)
            {
                throw new NotSupportedException("ConjunctionDISI should call the two-phase iterator");
            }

            return it.NextDoc();
        }

        public override int Advance(int target)
        {
            if (twoPhaseIterator != null)
            {
                throw new NotSupportedException("ConjunctionDISI should call the two-phase iterator");
            }

            return it.Advance(target);
        }

        public override long Cost()
        {
            if (twoPhaseIterator != null)
            {
                throw new NotSupportedException("ConjunctionDISI should call the two-phase iterator");
            }

            return it.Cost();
        }
    }

    private sealed class AnonymousScorer : Scorer
    {
        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousDocIdSetIterator1(twoPhaseIterator, it);
        }

        public override TwoPhaseIterator TwoPhaseIterator()
        {
            return twoPhaseIterator;
        }

        public override int DocID()
        {
            if (twoPhaseIterator != null)
            {
                throw new NotSupportedException("ConjunctionDISI should call the two-phase iterator");
            }

            return it.DocID();
        }

        public override float Score()
        {
            return 0;
        }

        public override float GetMaxScore(int upTo)
        {
            return 0;
        }

        private readonly TwoPhaseIterator twoPhaseIterator;
        private readonly DocIdSetIterator it;
        public AnonymousScorer(TwoPhaseIterator twoPhaseIterator, DocIdSetIterator it)
        {
            this.twoPhaseIterator = twoPhaseIterator;
            this.it = it;
        }
    }

    private static FixedBitSet RandomSet(int maxDoc)
    {
        var random = NonAssertingRandom(Random());
        int step = TestUtil.NextInt(random, 1, 10);
        FixedBitSet set = new FixedBitSet(maxDoc);
        for (int doc = random.NextInt(step); doc < maxDoc; doc += TestUtil.NextInt(random, 1, step))
        {
            set.Set(doc);
        }

        return set;
    }

    private static FixedBitSet ClearRandomBits(FixedBitSet other)
    {
        var random = NonAssertingRandom(Random());
        FixedBitSet set = new FixedBitSet(other.Length());
        set.Or(other);
        for (int i = 0; i < set.Length(); ++i)
        {
            if (random.NextBoolean())
            {
                set.Clear(i);
            }
        }

        return set;
    }

    private static FixedBitSet Intersect(FixedBitSet[] bitSets)
    {
        FixedBitSet intersection = new FixedBitSet(bitSets[0].Length());
        intersection.Or(bitSets[0]);
        for (int i = 1; i < bitSets.Length; ++i)
        {
            intersection.And(bitSets[i]);
        }

        return intersection;
    }

    private static FixedBitSet ToBitSet(int maxDoc, DocIdSetIterator iterator)
    {
        FixedBitSet set = new FixedBitSet(maxDoc);
        for (int doc = iterator.NextDoc(); doc != NO_MORE_DOCS; doc = iterator.NextDoc())
        {
            set.Set(doc);
        }

        return set;
    }

    private static DocIdSetIterator BitSetConjunction(FixedBitSet lead, params FixedBitSet[] bitSetFilters)
    {
        List<DocIdSetIterator> iterators = new List<DocIdSetIterator>();
        iterators.Add(AnonymizeIterator(new BitDocIdSet(lead).GetEnumerator()));
        foreach (FixedBitSet filter in bitSetFilters)
        {
            iterators.Add(new BitDocIdSet(filter).GetEnumerator());
        }

        return ConjunctionUtils.IntersectIterators(iterators);
    }

    // Test that the conjunction iterator is correct
    public virtual void TestConjunction()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 100, 10000);
            int numIterators = TestUtil.NextInt(Random(), 2, 5);
            FixedBitSet[] sets = new FixedBitSet[numIterators];
            Scorer[] iterators = new Scorer[numIterators];
            for (int i = 0; i < iterators.Length; ++i)
            {
                FixedBitSet set = RandomSet(maxDoc);
                switch (Random().NextInt(3))
                {
                    case 0:
                        // simple iterator
                        sets[i] = set;
                        iterators[i] = new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, AnonymizeIterator(new BitDocIdSet(set).GetEnumerator()));
                        break;
                    case 1:
                        // bitSet iterator
                        sets[i] = set;
                        iterators[i] = new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, new BitDocIdSet(set).GetEnumerator());
                        break;
                    default:
                        // scorer with approximation
                        FixedBitSet confirmed = ClearRandomBits(set);
                        sets[i] = confirmed;
                        TwoPhaseIterator approximation = Approximation(new BitDocIdSet(set).GetEnumerator(), confirmed);
                        iterators[i] = Scorer(approximation);
                        break;
                }
            }

            DocIdSetIterator conjunction = ConjunctionUtils.IntersectScorers(DummyArrays.AsList(iterators));
            AssertEquals(Intersect(sets), ToBitSet(maxDoc, conjunction));
        }
    }

    // Test that the conjunction approximation is correct
    public virtual void TestConjunctionApproximation()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 100, 10000);
            int numIterators = TestUtil.NextInt(Random(), 2, 5);
            FixedBitSet[] sets = new FixedBitSet[numIterators];
            Scorer[] iterators = new Scorer[numIterators];
            bool hasApproximation = false;
            for (int i = 0; i < iterators.Length; ++i)
            {
                FixedBitSet set = RandomSet(maxDoc);
                if (Random().NextBoolean())
                {
                    // simple iterator
                    sets[i] = set;
                    iterators[i] = new ConstantScoreScorer(0F, ScoreMode.COMPLETE_NO_SCORES, new BitDocIdSet(set).GetEnumerator());
                }
                else
                {
                    // scorer with approximation
                    FixedBitSet confirmed = ClearRandomBits(set);
                    sets[i] = confirmed;
                    TwoPhaseIterator approximation = Approximation(new BitDocIdSet(set).GetEnumerator(), confirmed);
                    iterators[i] = Scorer(approximation);
                    hasApproximation = true;
                }
            }

            DocIdSetIterator conjunction = ConjunctionUtils.IntersectScorers(DummyArrays.AsList(iterators));
            TwoPhaseIterator twoPhaseIterator = TwoPhaseIterator.Unwrap(conjunction);
            AssertEquals(hasApproximation, twoPhaseIterator != null);
            if (hasApproximation)
            {
                AssertEquals(Intersect(sets), ToBitSet(maxDoc, TwoPhaseIterator.AsDocIdSetIterator(twoPhaseIterator)));
            }
        }
    }

    // This test makes sure that when nesting scorers with ConjunctionDISI, confirmations are pushed
    // to the root.
    public virtual void TestRecursiveConjunctionApproximation()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 100, 10000);
            int numIterators = TestUtil.NextInt(Random(), 2, 5);
            FixedBitSet[] sets = new FixedBitSet[numIterators];
            Scorer conjunction = null;
            bool hasApproximation = false;
            for (int i = 0; i < numIterators; ++i)
            {
                FixedBitSet set = RandomSet(maxDoc);
                Scorer newIterator;
                switch (Random().NextInt(3))
                {
                    case 0:
                        // simple iterator
                        sets[i] = set;
                        newIterator = new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, AnonymizeIterator(new BitDocIdSet(set).GetEnumerator()));
                        break;
                    case 1:
                        // bitSet iterator
                        sets[i] = set;
                        newIterator = new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, new BitDocIdSet(set).GetEnumerator());
                        break;
                    default:
                        // scorer with approximation
                        FixedBitSet confirmed = ClearRandomBits(set);
                        sets[i] = confirmed;
                        TwoPhaseIterator approximation = Approximation(new BitDocIdSet(set).GetEnumerator(), confirmed);
                        newIterator = Scorer(approximation);
                        hasApproximation = true;
                        break;
                }

                if (conjunction == null)
                {
                    conjunction = newIterator;
                }
                else
                {
                    DocIdSetIterator conj = ConjunctionUtils.IntersectScorers(DummyArrays.AsList(conjunction, newIterator));
                    conjunction = Scorer(conj, TwoPhaseIterator.Unwrap(conj));
                }
            }

            TwoPhaseIterator twoPhaseIterator = conjunction.TwoPhaseIterator();
            AssertEquals(hasApproximation, twoPhaseIterator != null);
            if (hasApproximation)
            {
                AssertEquals(Intersect(sets), ToBitSet(maxDoc, TwoPhaseIterator.AsDocIdSetIterator(twoPhaseIterator)));
            }
            else
            {
                AssertEquals(Intersect(sets), ToBitSet(maxDoc, conjunction.GetEnumerator()));
            }
        }
    }

    public virtual void TestCollapseSubConjunctions(bool wrapWithScorer)
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 100, 10000);
            int numIterators = TestUtil.NextInt(Random(), 5, 10);
            FixedBitSet[] sets = new FixedBitSet[numIterators];
            IList<Scorer> scorers = new List<Scorer>();
            for (int i = 0; i < numIterators; ++i)
            {
                FixedBitSet set = RandomSet(maxDoc);
                if (Random().NextBoolean())
                {
                    // simple iterator
                    sets[i] = set;
                    scorers.Add(new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, new BitDocIdSet(set).GetEnumerator()));
                }
                else
                {
                    // scorer with approximation
                    FixedBitSet confirmed = ClearRandomBits(set);
                    sets[i] = confirmed;
                    TwoPhaseIterator approximation = Approximation(new BitDocIdSet(set).GetEnumerator(), confirmed);
                    scorers.Add(Scorer(approximation));
                }
            }

            // make some sub sequences into sub conjunctions
            int subIters = AtLeast(3);
            for (int subIter = 0; subIter < subIters && scorers.Count > 3; ++subIter)
            {
                int subSeqStart = TestUtil.NextInt(Random(), 0, scorers.Count - 2);
                int subSeqEnd = TestUtil.NextInt(Random(), subSeqStart + 2, scorers.Count);
                IList<Scorer> subIterators = scorers.SubList(subSeqStart, subSeqEnd);
                Scorer subConjunction;
                if (wrapWithScorer)
                {
                    subConjunction = new ConjunctionScorer(subIterators, Collections.EmptyList<Scorer>());
                }
                else
                {
                    subConjunction = new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, ConjunctionUtils.IntersectScorers(subIterators));
                }

                scorers[subSeqStart] = subConjunction;
                int toRemove = subSeqEnd - subSeqStart - 1;
                while (toRemove-- > 0)
                {
                    scorers.Remove(subSeqStart + 1);
                }
            }

            if (scorers.Count == 1)
            {
                // ConjunctionDISI needs two iterators
                scorers.Add(new ConstantScoreScorer(0F, ScoreMode.TOP_SCORES, DocIdSetIterator.All(maxDoc)));
            }

            DocIdSetIterator conjunction = ConjunctionUtils.IntersectScorers(scorers);
            AssertEquals(Intersect(sets), ToBitSet(maxDoc, conjunction));
        }
    }

    public virtual void TestCollapseSubConjunctionDISIs()
    {
        TestCollapseSubConjunctions(false);
    }

    public virtual void TestCollapseSubConjunctionScorers()
    {
        TestCollapseSubConjunctions(true);
    }

    public virtual void TestIllegalAdvancementOfSubIteratorsTripsAssertion()
    {
        AssumeTrue("Assertions must be enabled for this test!", TEST_ASSERTS_ENABLED);
        int maxDoc = 100;
        int numIterators = TestUtil.NextInt(Random(), 2, 5);
        FixedBitSet set = RandomSet(maxDoc);
        DocIdSetIterator[] iterators = new DocIdSetIterator[numIterators];
        for (int i = 0; i < iterators.Length; ++i)
        {
            iterators[i] = new BitDocIdSet(set).GetEnumerator();
        }

        DocIdSetIterator conjunction = ConjunctionUtils.IntersectIterators(DummyArrays.AsList(iterators));
        int idx = TestUtil.NextInt(Random(), 0, iterators.Length - 1);
        iterators[idx].NextDoc(); // illegally advancing one of the sub-iterators outside of the conjunction
        // iterator
        InvalidOperationException ex = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => conjunction.NextDoc()));
        AssertEquals("Sub-iterators of ConjunctionDISI are not on the same document!", ex.GetMessage());
    }

    public virtual void TestBitSetConjunctionDISIDocIDOnExhaust()
    {
        int numBitSetIterators = TestUtil.NextInt(Random(), 2, 5);
        DocIdSetIterator[] iterators = new DocIdSetIterator[numBitSetIterators + 1];
        // Create sparse DocIdSetIterator with a single match that is greater than lengths of bitset
        // iterators
        int maxBitSetLength = 1000;
        int minBitSetLength = 2;
        int leadMaxDoc = maxBitSetLength + 1;
        iterators[iterators.Length - 1] = DocIdSetIterator.Range(leadMaxDoc, leadMaxDoc + 1);
        for (int i = 0; i < numBitSetIterators; i++)
        {
            int bitSetLength = TestUtil.NextInt(Random(), minBitSetLength, maxBitSetLength);
            FixedBitSet bitSet = new FixedBitSet(bitSetLength);
            bitSet.Set(0, bitSetLength - 1);
            iterators[i] = new BitDocIdSet(bitSet).GetEnumerator();
        }

        DocIdSetIterator conjunction = ConjunctionUtils.IntersectIterators(DummyArrays.AsList(iterators));
        AssertEquals(NO_MORE_DOCS, conjunction.NextDoc());
        AssertEquals(NO_MORE_DOCS, conjunction.DocID());
    }

    public virtual void TestBitSetConjunctionIntoBitSet()
    {
        int maxDoc = 9000;
        FixedBitSet lead = new FixedBitSet(maxDoc);
        foreach (int doc in new int[] { 1, 2, 4, 4097, 4100, 8190 })
        {
            lead.Set(doc);
        }

        FixedBitSet filter1 = new FixedBitSet(maxDoc);
        foreach (int doc in new int[] { 2, 4, 4100, 8190 })
        {
            filter1.Set(doc);
        }

        FixedBitSet filter2 = new FixedBitSet(maxDoc);
        foreach (int doc in new int[] { 2, 4100, 8190 })
        {
            filter2.Set(doc);
        }

        DocIdSetIterator conjunction = BitSetConjunction(lead, filter1, filter2);
        AssertEquals(2, conjunction.NextDoc());
        FixedBitSet actual = new FixedBitSet(maxDoc);
        actual.Set(1234);
        conjunction.IntoBitSet(5000, actual, 0);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        expected.Set(2);
        expected.Set(1234);
        expected.Set(4100);
        AssertEquals(expected, actual);
        AssertEquals(8190, conjunction.DocID());
        AssertEquals(NO_MORE_DOCS, conjunction.NextDoc());
    }

    public virtual void TestBitSetConjunctionIntoBitSetMultipleWindows()
    {
        int maxDoc = 9000;
        FixedBitSet lead = new FixedBitSet(maxDoc);
        FixedBitSet filter = new FixedBitSet(maxDoc);
        foreach (int doc in new int[] { 2, 4100, 8190 })
        {
            lead.Set(doc);
            filter.Set(doc);
        }

        DocIdSetIterator conjunction = BitSetConjunction(lead, filter);
        AssertEquals(2, conjunction.NextDoc());
        FixedBitSet firstWindow = new FixedBitSet(4096);
        conjunction.IntoBitSet(4096, firstWindow, 0);
        AssertTrue(firstWindow[2]);
        AssertEquals(1, firstWindow.Cardinality());
        AssertEquals(4100, conjunction.DocID());
        FixedBitSet secondWindow = new FixedBitSet(4096);
        conjunction.IntoBitSet(8192, secondWindow, 4096);
        AssertTrue(secondWindow[4]);
        AssertTrue(secondWindow[4094]);
        AssertEquals(2, secondWindow.Cardinality());
        AssertEquals(NO_MORE_DOCS, conjunction.DocID());
    }

    public virtual void TestBitSetConjunctionIntoBitSetIgnoresLeadOnlyDocsPastDestination()
    {
        FixedBitSet lead = new FixedBitSet(20);
        lead.Set(2);
        lead.Set(10);
        FixedBitSet filter = new FixedBitSet(20);
        filter.Set(2);
        DocIdSetIterator conjunction = BitSetConjunction(lead, filter);
        AssertEquals(2, conjunction.NextDoc());
        FixedBitSet actual = new FixedBitSet(5);
        conjunction.IntoBitSet(20, actual, 0);
        AssertTrue(actual[2]);
        AssertEquals(1, actual.Cardinality());
        AssertEquals(NO_MORE_DOCS, conjunction.DocID());
    }

    public virtual void TestBitSetConjunctionIntoBitSetUsesBulkPathWhenLeadCostIsHigh()
    {
        int maxDoc = 9000;
        int[] docs = new int[] { 2, 4, 4100, 8190 };
        CountingDocIdSetIterator lead = new CountingDocIdSetIterator(docs, 4096);
        FixedBitSet filter = new FixedBitSet(maxDoc);
        filter.Set(0, maxDoc);
        DocIdSetIterator conjunction = ConjunctionUtils.IntersectIterators(new List<DocIdSetIterator> { lead, new BitDocIdSet(filter).GetEnumerator() });
        AssertEquals(2, conjunction.NextDoc());
        FixedBitSet actual = new FixedBitSet(4096);
        conjunction.IntoBitSet(4096, actual, 0);
        AssertTrue(actual[2]);
        AssertTrue(actual[4]);
        AssertEquals(2, actual.Cardinality());
        AssertEquals(1, lead.intoBitSetCalls);
        AssertEquals(4100, conjunction.DocID());
    }

    public virtual void TestBitSetConjunctionIntoBitSetUsesPerDocPathWhenLeadCostIsLow()
    {
        int maxDoc = 9000;
        int[] docs = new int[] { 2, 4, 4100, 8190 };
        CountingDocIdSetIterator lead = new CountingDocIdSetIterator(docs, 4);
        FixedBitSet filter = new FixedBitSet(maxDoc);
        filter.Set(0, maxDoc);
        DocIdSetIterator conjunction = ConjunctionUtils.IntersectIterators(new List<DocIdSetIterator> { lead, new BitDocIdSet(filter).GetEnumerator() });
        AssertEquals(2, conjunction.NextDoc());
        FixedBitSet actual = new FixedBitSet(4096);
        conjunction.IntoBitSet(4096, actual, 0);
        AssertTrue(actual[2]);
        AssertTrue(actual[4]);
        AssertEquals(2, actual.Cardinality());
        AssertEquals(0, lead.intoBitSetCalls);
        AssertEquals(4100, conjunction.DocID());
    }

    private class CountingDocIdSetIterator : DocIdSetIterator
    {
        private readonly int[] docs;
        private readonly long cost;
        private int index = -1;
        private int doc = -1;
        internal int intoBitSetCalls;
        internal CountingDocIdSetIterator(int[] docs, long cost)
        {
            this.docs = docs;
            this.cost = cost;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (++index == docs.Length)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = docs[index];
        }

        public override int Advance(int target)
        {
            while (doc < target)
            {
                NextDoc();
            }

            return doc;
        }

        public override long Cost()
        {
            return cost;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            ++intoBitSetCalls;
            base.IntoBitSet(upTo, bitSet, offset);
        }
    }
}