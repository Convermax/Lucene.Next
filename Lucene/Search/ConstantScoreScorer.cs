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
            @delegate.IntoBitSet(upTo, bitSet, offset);
            doc = @delegate.DocID();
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
            this.approximation = new DocIdSetIteratorWrapper(twoPhaseIterator.Approximation());
            this.twoPhaseIterator = new AnonymousTwoPhaseIterator(this.approximation, twoPhaseIterator);
        }
        else
        {
            this.approximation = twoPhaseIterator.Approximation();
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

    public override void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
    {
        int batchSize = 64;
        buffer.GrowNoCopy(batchSize);
        int size = 0;
        DocIdSetIterator iterator = GetEnumerator();
        for (int doc = iterator.DocID(); doc < upTo && size < batchSize; doc = iterator.NextDoc())
        {
            if (liveDocs == null || liveDocs[doc])
            {
                buffer.docs[size] = doc;
                ++size;
            }
        }

        DummyArrays.Fill(buffer.features, 0, size, score);
        buffer.size = size;
    }
}