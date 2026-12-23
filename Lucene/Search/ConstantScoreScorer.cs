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
public sealed class ConstantScoreScorer : Scorer
{
    private class DocIdSetIteratorWrapper : DocIdSetIterator
    {
        internal int doc = -1;
        internal DocIdSetIterator @delegate;
        internal DocIdSetIteratorWrapper(DocIdSetIterator @delegate)
        {
            this.@delegate = @delegate;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return doc = @delegate.NextDoc();
        }

        public override int Advance(int target)
        {
            return doc = @delegate.Advance(target);
        }

        public override long Cost()
        {
            return @delegate.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (doc != @delegate.DocID())
            {
                // The delegate was swapped for an empty iterator (see setMinCompetitiveScore); the
                // default implementation terminates via nextDoc() without touching the stale delegate
                // position.
                base.IntoBitSet(upTo, bitSet, offset);
                return;
            }

            @delegate.IntoBitSet(upTo, bitSet, offset);
            doc = @delegate.DocID();
        }

        public override int IntoArray(int upTo, int[] docs)
        {
            if (doc != @delegate.DocID())
            {
                // See #intoBitSet.
                return base.IntoArray(upTo, docs);
            }

            int size = @delegate.IntoArray(upTo, docs);
            doc = @delegate.DocID();
            return size;
        }
    }

    private readonly float score;
    private readonly ScoreMode scoreMode;
    private readonly DocIdSetIterator approximation;
    private readonly TwoPhaseIterator twoPhaseIterator;
    private readonly DocIdSetIterator disi;
    /// <summary>
    /// Constructor based on a {@link DocIdSetIterator} which will be used to drive iteration. Two
    /// phase iteration will not be supported.
    /// </summary>
    /// <param name = "score">the score to return on each document</param>
    /// <param name = "scoreMode">the score mode</param>
    /// <param name = "disi">the iterator that defines matching documents</param>
    public ConstantScoreScorer(float score, ScoreMode scoreMode, DocIdSetIterator disi)
    {
        this.score = score;
        this.scoreMode = scoreMode;
        // TODO: Only wrap when it is the top-level scoring clause? See
        // ScorerSupplier#setTopLevelScoringClause
        this.approximation = scoreMode == ScoreMode.TOP_SCORES ? new DocIdSetIteratorWrapper(disi) : disi;
        this.twoPhaseIterator = null;
        this.disi = this.approximation;
    }

    /// <summary>
    /// Constructor based on a {@link TwoPhaseIterator}. In that case the {@link Scorer} will support
    /// two-phase iteration.
    /// </summary>
    /// <param name = "score">the score to return on each document</param>
    /// <param name = "scoreMode">the score mode</param>
    /// <param name = "twoPhaseIterator">the iterator that defines matching documents</param>
    public ConstantScoreScorer(float score, ScoreMode scoreMode, TwoPhaseIterator twoPhaseIterator)
    {
        this.score = score;
        this.scoreMode = scoreMode;
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            // TODO: Only wrap when it is the top-level scoring clause? See
            // ScorerSupplier#setTopLevelScoringClause
            this.approximation = new DocIdSetIteratorWrapper(twoPhaseIterator.approximation);
            this.twoPhaseIterator = new AnonymousTwoPhaseIterator(this.approximation, twoPhaseIterator);
        }
        else
        {
            this.approximation = twoPhaseIterator.approximation;
            this.twoPhaseIterator = twoPhaseIterator;
        }

        this.disi = Search.TwoPhaseIterator.AsDocIdSetIterator(this.twoPhaseIterator);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.twoPhaseIterator.Matches();
        }

        public override float MatchCost()
        {
            return this.twoPhaseIterator.MatchCost();
        }

        private readonly Lucene.Search.DocIdSetIterator approximation;
        private readonly TwoPhaseIterator twoPhaseIterator;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, TwoPhaseIterator twoPhaseIterator) : base(approximation)
        {
            this.twoPhaseIterator = twoPhaseIterator;
        }
    }

    public override float GetMaxScore(int upTo)
    {
        return score;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        if (scoreMode == ScoreMode.TOP_SCORES && minScore > score)
        {
            ((DocIdSetIteratorWrapper)(approximation)).@delegate = DocIdSetIterator.Empty();
        }
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return disi;
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return twoPhaseIterator;
    }

    public override int DocID()
    {
        return disi.DocID();
    }

    public override float Score()
    {
        return score;
    }

    // Number of doc IDs that a single #nextDocsAndScores call loads at a time. It matches
    // MaxScoreBulkScorer#INNER_WINDOW_SIZE, so that iterators which load doc IDs in bulk, such as
    // disjunctions, can cover a full inner scoring window in a single call.
    private static readonly int BATCH_SIZE = 4096;

    public override void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
    {
        DocIdSetIterator iterator = GetEnumerator();
        buffer.GrowNoCopy(BATCH_SIZE);
        for (;;)
        {
            buffer.size = iterator.IntoArray(upTo, buffer.docs);
            DummyArrays.Fill(buffer.features, 0, buffer.size, score);
            if (liveDocs == null || buffer.size == 0)
            {
                break;
            }

            buffer.Apply(liveDocs);
            // An empty buffer indicates that there are no docs left before upTo. We may be unlucky, and
            // there are docs left, but all docs from the current batch happen to be marked as deleted.
            // So we need to iterate until we find a batch that has at least one non-deleted doc.
            if (buffer.size != 0)
            {
                break;
            }
        }
    }
}