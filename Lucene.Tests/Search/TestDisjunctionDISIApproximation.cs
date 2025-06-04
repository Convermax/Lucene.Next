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