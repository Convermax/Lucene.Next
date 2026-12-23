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
public class TestDisjunctionDISIApproximation : LuceneTestCase
{
    public virtual void TestDocIDRunEnd()
    {
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 30000);
        DocIdSetIterator clause2 = DocIdSetIterator.Range(20000, 50000);
        DocIdSetIterator clause3 = DocIdSetIterator.Range(60000, 60001);
        Scorer scorer1 = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause1);
        Scorer scorer2 = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause2);
        Scorer scorer3 = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause3);
        DocIdSetIterator iterator = new DisjunctionDISIApproximation(DummyArrays.AsList(new DisiWrapper(scorer1, false), new DisiWrapper(scorer2, false), new DisiWrapper(scorer3, false)), 100000);
        AssertEquals(10000, iterator.NextDoc());
        AssertEquals(30000, iterator.DocIDRunEnd());
        AssertEquals(25000, iterator.Advance(25000));
        AssertEquals(50000, iterator.DocIDRunEnd());
        AssertEquals(60000, iterator.Advance(50000));
        AssertEquals(60001, iterator.DocIDRunEnd());
    }

    public virtual void TestDocIDRunEndOnlyUsesLeadIteratorsWhenBothClausesMatchAndOtherHasLongerRun()
    {
        DocIdSetIterator heapClause = DocIdSetIterator.Range(100, 110);
        DocIdSetIterator otherIteratorClause = DocIdSetIterator.Range(100, 200);
        Scorer heapScorer = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, heapClause);
        Scorer otherIteratorScorer = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, otherIteratorClause);
        DocIdSetIterator iterator = new DisjunctionDISIApproximation(DummyArrays.AsList(new DisiWrapper(heapScorer, false), new DisiWrapper(otherIteratorScorer, false)), 10);
        // Both clauses match doc 100, but the longer otherIterator run is ignored.
        AssertEquals(100, iterator.NextDoc());
        AssertEquals(110, iterator.DocIDRunEnd());
    }

    public virtual void TestIntoArray()
    {
        DisjunctionDISIApproximation iterator = Disjunction(100_000, DocIdSetIterator.Range(10, 20), DocIdSetIterator.Range(15, 30));
        AssertEquals(10, iterator.NextDoc());

        // The bulk window is bounded by the length of the target array, so that no match is dropped.
        int[] docs = new int[8];
        AssertEquals(8, iterator.IntoArray(DocIdSetIterator.NO_MORE_DOCS, docs));
        AssertArrayEquals(new int[] { 10, 11, 12, 13, 14, 15, 16, 17 }, docs);
        AssertEquals(18, iterator.DocID());

        docs = new int[64];
        AssertEquals(12, iterator.IntoArray(DocIdSetIterator.NO_MORE_DOCS, docs));
        for (int i = 0; i < 12; ++i)
        {
            AssertEquals(18 + i, docs[i]);
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.DocID());
        AssertEquals(0, iterator.IntoArray(DocIdSetIterator.NO_MORE_DOCS, docs));
    }

    public virtual void TestIntoArrayReturnsSameDocsAsNextDoc()
    {
        for (int iter = 0; iter < 100; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1, 20_000);
            int numClauses = TestUtil.NextInt(Random(), 2, 5);
            int[][] ranges = new int[numClauses][];
            for (int i = 0; i < numClauses; ++i)
            {
                int min = Random().NextInt(maxDoc);
                ranges[i] = new int[] { min, TestUtil.NextInt(Random(), min + 1, maxDoc + 1) };
            }

            long leadCost = Random().NextBoolean() ? 1 : long.MaxValue;

            IList<int> expected = new List<int>();
            DocIdSetIterator reference = Disjunction(leadCost, Ranges(ranges));
            for (int doc = reference.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = reference.NextDoc())
            {
                expected.Add(doc);
            }

            // #intoArray loads doc IDs by windows rather than one at a time, so it may return fewer doc
            // IDs per call than the default implementation. It must still return the exact same doc IDs
            // overall, and never return an empty array while doc IDs below upTo remain.
            IList<int> actual = new List<int>();
            DocIdSetIterator iterator = Disjunction(leadCost, Ranges(ranges));
            iterator.NextDoc();
            while (iterator.DocID() != DocIdSetIterator.NO_MORE_DOCS)
            {
                int[] docs = new int[TestUtil.NextInt(Random(), 1, 4096)];
                int upTo = iterator.DocID() + Random().NextInt(5_000);
                int size = iterator.IntoArray(upTo, docs);
                if (size == 0)
                {
                    AssertTrue(iterator.DocID() >= upTo);
                    continue;
                }

                AssertTrue(size <= docs.Length);
                for (int i = 0; i < size; ++i)
                {
                    AssertTrue(docs[i] < upTo);
                    actual.Add(docs[i]);
                }

                AssertTrue(iterator.DocID() > docs[size - 1]);
            }

            AssertEquals(expected, actual);
        }
    }

    private static DocIdSetIterator[] Ranges(int[][] ranges)
    {
        DocIdSetIterator[] iterators = new DocIdSetIterator[ranges.Length];
        for (int i = 0; i < ranges.Length; ++i)
        {
            iterators[i] = DocIdSetIterator.Range(ranges[i][0], ranges[i][1]);
        }

        return iterators;
    }

    private static DisjunctionDISIApproximation Disjunction(long leadCost, params DocIdSetIterator[] clauses)
    {
        IList<DisiWrapper> wrappers = new List<DisiWrapper>();
        foreach (DocIdSetIterator clause in clauses)
        {
            wrappers.Add(new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause), false));
        }

        return new DisjunctionDISIApproximation(wrappers, leadCost);
    }

    public virtual void TestDocIDRunEndDoesNotScanOtherIterators()
    {
        DocIdSetIterator clause1 = DocIdSetIterator.Range(10000, 30000);
        DocIdSetIterator clause2 = DocIdSetIterator.Range(20000, 50000);
        DocIdSetIterator clause3 = DocIdSetIterator.Range(60000, 60001);
        Scorer scorer1 = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause1);
        Scorer scorer2 = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause2);
        Scorer scorer3 = new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, clause3);
        DocIdSetIterator iterator = new DisjunctionDISIApproximation(DummyArrays.AsList(new DisiWrapper(scorer1, false), new DisiWrapper(scorer2, false), new DisiWrapper(scorer3, false)), 1);
        AssertEquals(10000, iterator.NextDoc());
        AssertEquals(10001, iterator.DocIDRunEnd());
        AssertEquals(25000, iterator.Advance(25000));
        AssertEquals(25001, iterator.DocIDRunEnd());
        AssertEquals(60000, iterator.Advance(50000));
        AssertEquals(60001, iterator.DocIDRunEnd());
    }
}