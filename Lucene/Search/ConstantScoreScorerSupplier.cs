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
public abstract class ConstantScoreScorerSupplier : ScorerSupplier
{
    /// <summary>
    /// Create a {@link ConstantScoreScorerSupplier} that matches all docs in [0, maxDoc).
    /// </summary>
    public static ConstantScoreScorerSupplier MatchAll(float score, ScoreMode scoreMode, int maxDoc)
    {
        return FromIterator(DocIdSetIterator.All(maxDoc), score, scoreMode, maxDoc);
    }

    /// <summary>
    /// Create a {@link ConstantScoreScorerSupplier} for the given iterator.
    /// </summary>
    public static ConstantScoreScorerSupplier FromIterator(DocIdSetIterator iterator, float score, ScoreMode scoreMode, int maxDoc)
    {
        return new AnonymousConstantScoreScorerSupplier(score, scoreMode, maxDoc, iterator);
    }

    private sealed class AnonymousConstantScoreScorerSupplier : ConstantScoreScorerSupplier
    {
        public override long Cost()
        {
            return iterator.Cost();
        }

        public override DocIdSetIterator GetEnumerator(long leadCost)
        {
            return iterator;
        }

        private readonly float score;
        private readonly Lucene.Search.ScoreMode scoreMode;
        private readonly int maxDoc;
        private readonly DocIdSetIterator iterator;
        public AnonymousConstantScoreScorerSupplier(float score, Lucene.Search.ScoreMode scoreMode, int maxDoc, DocIdSetIterator iterator) : base(score, scoreMode, maxDoc)
        {
            this.score = score;
            this.scoreMode = scoreMode;
            this.maxDoc = maxDoc;
            this.iterator = iterator;
        }
    }

    private readonly ScoreMode scoreMode;
    private readonly float score;
    private readonly int maxDoc;
    /// <summary>
    /// Constructor, invoked by sub-classes.
    /// </summary>
    protected ConstantScoreScorerSupplier(float score, ScoreMode scoreMode, int maxDoc)
    {
        this.scoreMode = scoreMode;
        this.score = score;
        this.maxDoc = maxDoc;
    }

    /// <summary>
    /// Return an iterator given the cost of the leading clause.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator(long leadCost);
    public override Scorer Get(long leadCost)
    {
        DocIdSetIterator iterator = GetEnumerator(leadCost);
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iterator);
        if (twoPhase == null)
        {
            return new ConstantScoreScorer(score, scoreMode, iterator);
        }
        else
        {
            return new ConstantScoreScorer(score, scoreMode, twoPhase);
        }
    }

    public override BulkScorer BulkScorer()
    {
        DocIdSetIterator iterator = GetEnumerator(long.MaxValue);
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iterator);
        if (maxDoc >= DenseConjunctionBulkScorer.WINDOW_SIZE / 2 && iterator.Cost() >= maxDoc / DenseConjunctionBulkScorer.DENSITY_THRESHOLD_INVERSE)
        {
            IList<DocIdSetIterator> iterators;
            IList<TwoPhaseIterator> twoPhases;
            if (twoPhase == null)
            {
                iterators = Collections.SingletonList(iterator);
                twoPhases = Collections.EmptyList<TwoPhaseIterator>();
            }
            else
            {
                iterators = Collections.EmptyList<DocIdSetIterator>();
                twoPhases = Collections.SingletonList(twoPhase);
            }

            return new DenseConjunctionBulkScorer(iterators, twoPhases, maxDoc, score);
        }
        else if (scoreMode.NeedsScores() == false && (twoPhase != null || iterator.Cost() >= maxDoc / ConstantScoreBulkScorer.SPARSE_THRESHOLD_INVERSE))
        {
            // Collect window-by-window via intoBitSet. For a two-phase iterator this confirms matches in
            // its (possibly bulk) intoBitSet; the only overhead over a plain leap-frog is the reusable
            // window bit set, which buys batched live-docs masking and bulk collection in return. Plain
            // iterators that are expected to be sparse are collected one doc at a time instead.
            return twoPhase == null ? new ConstantScoreBulkScorer(score, scoreMode, iterator) : new ConstantScoreBulkScorer(score, scoreMode, twoPhase);
        }
        else
        {
            Scorer scorer = twoPhase == null ? new ConstantScoreScorer(score, scoreMode, iterator) : new ConstantScoreScorer(score, scoreMode, twoPhase);
            return new Weight.DefaultBulkScorer(scorer);
        }
    }
}