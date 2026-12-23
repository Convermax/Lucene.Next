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
public class TestConstantScoreBulkScorer : LuceneTestCase
{
    /// <summary>
    /// A two-phase iterator that advertises a bulk {@link TwoPhaseIterator#intoBitSet}. Its
    /// approximation is a superset of the actual matches, so {@link #matches()} genuinely filters.
    /// </summary>
    private class BulkTwoPhase : TwoPhaseIterator
    {
        private readonly FixedBitSet matchSet;
        internal BulkTwoPhase(FixedBitSet approximation, FixedBitSet matchSet) : base(new BitSetIterator(approximation, approximation.ApproximateCardinality()))
        {
            this.matchSet = matchSet;
        }

        public override bool Matches()
        {
            return matchSet[approximation.DocID()];
        }

        public override float MatchCost()
        {
            return 1F;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            for (int doc = approximation.DocID(); doc < upTo; doc = approximation.NextDoc())
            {
                if (matchSet[doc])
                {
                    bitSet.Set(doc - offset);
                }
            }
        }
    }

    private FixedBitSet ModBitSet(int maxDoc, int step)
    {
        FixedBitSet bits = new FixedBitSet(maxDoc);
        for (int i = Random().NextInt(step); i < maxDoc; i += step)
        {
            bits.Set(i);
        }

        return bits;
    }

    private FixedBitSet SupersetOf(FixedBitSet matchSet, int maxDoc)
    {
        FixedBitSet approx = matchSet.Clone();
        approx.Or(ModBitSet(maxDoc, TestUtil.NextInt(Random(), 2, 8)));
        return approx;
    }

    private static FixedBitSet Collect(BulkScorer scorer, int maxDoc, Bits acceptDocs)
    {
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector(result), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
        return result;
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

    public virtual void TestBulkTwoPhaseCollectsExactMatches()
    {
        int maxDoc = 100000;
        FixedBitSet match = ModBitSet(maxDoc, TestUtil.NextInt(Random(), 2, 50));
        BulkScorer scorer = new ConstantScoreBulkScorer(1F, ScoreMode.COMPLETE_NO_SCORES, new BulkTwoPhase(SupersetOf(match, maxDoc), match));
        // AssertingBulkScorer randomly splits the scored range into smaller ranges.
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        AssertEquals(match, Collect(scorer, maxDoc, null));
    }

    public virtual void TestBulkTwoPhaseWithAcceptDocs()
    {
        int maxDoc = 100000;
        FixedBitSet match = ModBitSet(maxDoc, 5);
        FixedBitSet acceptDocs = ModBitSet(maxDoc, 2);
        BulkScorer scorer = new ConstantScoreBulkScorer(1F, ScoreMode.COMPLETE_NO_SCORES, new BulkTwoPhase(SupersetOf(match, maxDoc), match));
        scorer = AssertingBulkScorer.Wrap(Random(), scorer, maxDoc);
        FixedBitSet expected = match.Clone();
        expected.And(acceptDocs);
        AssertEquals(expected, Collect(scorer, maxDoc, acceptDocs));
    }

    /// <summary>
    /// The competitive-iterator path must confirm matches() before collecting.
    /// </summary>
    public virtual void TestBulkTwoPhaseWithCompetitiveIterator()
    {
        int maxDoc = 100000;
        FixedBitSet match = ModBitSet(maxDoc, 5);
        FixedBitSet competitive = ModBitSet(maxDoc, 7);
        BulkScorer scorer = new ConstantScoreBulkScorer(1F, ScoreMode.COMPLETE_NO_SCORES, new BulkTwoPhase(SupersetOf(match, maxDoc), match));
        FixedBitSet result = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector1(competitive, result), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        FixedBitSet expected = match.Clone();
        expected.And(competitive);
        AssertEquals(expected, result);
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        private readonly FixedBitSet result;
        private readonly DocIdSetIterator competitiveIt;

        public AnonymousLeafCollector1(FixedBitSet competitive, FixedBitSet result)
        {
            this.result = result;
            this.competitiveIt = new BitSetIterator(competitive, competitive.ApproximateCardinality());
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            result.Set(doc);
        }

        public DocIdSetIterator CompetitiveIterator()
        {
            return competitiveIt;
        }
    }

    public virtual void TestSupplierRoutesSparseBulkTwoPhase()
    {
        int maxDoc = 100000;
        // Sparse approximation (cardinality well below maxDoc/32) so it is not routed to
        // DenseConjunctionBulkScorer.
        FixedBitSet match = ModBitSet(maxDoc, 1000);
        ConstantScoreScorerSupplier supplier = ConstantScoreScorerSupplier.FromIterator(TwoPhaseIterator.AsDocIdSetIterator(new BulkTwoPhase(match.Clone(), match)), 1F, ScoreMode.COMPLETE_NO_SCORES, maxDoc);
        BulkScorer bulkScorer = supplier.BulkScorer();
        AssertTrue("expected ConstantScoreBulkScorer but got " + bulkScorer.GetType().GetName(), bulkScorer is ConstantScoreBulkScorer);
        AssertEquals(match, Collect(bulkScorer, maxDoc, null));
    }

    public virtual void TestSupplierRoutesPlainIteratorsByCost()
    {
        int maxDoc = 100_000;
        // Matches fewer than 1 doc out of SPARSE_THRESHOLD_INVERSE: collected one doc at a time.
        FixedBitSet sparse = ModBitSet(maxDoc, 1000);
        BulkScorer bulkScorer = ConstantScoreScorerSupplier.FromIterator(new BitSetIterator(sparse, sparse.Cardinality()), 1F, ScoreMode.COMPLETE_NO_SCORES, maxDoc).BulkScorer();
        AssertTrue("expected DefaultBulkScorer but got " + bulkScorer.GetType().GetName(), bulkScorer is Weight.DefaultBulkScorer);
        AssertEquals(sparse, Collect(bulkScorer, maxDoc, null));

        // Denser, but below the threshold of DenseConjunctionBulkScorer: collected through bit sets.
        FixedBitSet dense = ModBitSet(maxDoc, 64);
        bulkScorer = ConstantScoreScorerSupplier.FromIterator(new BitSetIterator(dense, dense.Cardinality()), 1F, ScoreMode.COMPLETE_NO_SCORES, maxDoc).BulkScorer();
        AssertTrue("expected ConstantScoreBulkScorer but got " + bulkScorer.GetType().GetName(), bulkScorer is ConstantScoreBulkScorer);
        AssertEquals(dense, Collect(bulkScorer, maxDoc, null));
    }

    public virtual void TestSupplierRoutesSparseNonBulkTwoPhase()
    {
        int maxDoc = 100000;
        FixedBitSet match = ModBitSet(maxDoc, 1000);
        // Even a two-phase iterator that doesn't override intoBitSet is routed to
        // ConstantScoreBulkScorer:
        // its default intoBitSet confirms matches one doc at a time, so this is no worse than leap-frog
        // while still batching live-docs masking and collection.
        ConstantScoreScorerSupplier supplier = ConstantScoreScorerSupplier.FromIterator(TwoPhaseIterator.AsDocIdSetIterator(new RandomTwoPhaseView(Random(), new BitSetIterator(match, match.ApproximateCardinality()))), 1F, ScoreMode.COMPLETE_NO_SCORES, maxDoc);
        BulkScorer bulkScorer = supplier.BulkScorer();
        AssertTrue("expected ConstantScoreBulkScorer but got " + bulkScorer.GetType().GetName(), bulkScorer is ConstantScoreBulkScorer);
        AssertEquals(match, Collect(bulkScorer, maxDoc, null));
    }

    /// <summary>
    /// The plain-iterator constructor must reject a {@link DocIdSetIterator} that wraps a {@link
    /// TwoPhaseIterator}: such an iterator has to go through the two-phase constructor so its
    /// (upTo-bounded) {@link TwoPhaseIterator#intoBitSet} confirms matches. If it slipped through as a
    /// plain iterator we would scan the bare approximation and lose the over-scan guarantee. {@link
    /// ConstantScoreScorerSupplier} already unwraps unconditionally, but this guard makes the
    /// invariant explicit and fail-fast for any future caller.
    /// </summary>
    public virtual void TestRejectsWrappedTwoPhaseOnPlainConstructor()
    {
        int maxDoc = 100000;
        FixedBitSet match = ModBitSet(maxDoc, 5);
        DocIdSetIterator wrapped = TwoPhaseIterator.AsDocIdSetIterator(new BulkTwoPhase(SupersetOf(match, maxDoc), match));
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new ConstantScoreBulkScorer(1F, ScoreMode.COMPLETE_NO_SCORES, wrapped)));
        AssertEquals("Iterator must not wrap a TwoPhaseIterator", e.GetMessage());
    }
}