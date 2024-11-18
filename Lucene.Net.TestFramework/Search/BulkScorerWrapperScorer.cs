using Lucene.Search;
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
public class BulkScorerWrapperScorer : Scorer
{
    private readonly BulkScorer scorer;
    private int i = -1;
    private int doc = -1;
    private int next = 0;
    private readonly int[] docs;
    private readonly float[] scores;
    private int bufferLength;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BulkScorerWrapperScorer(BulkScorer scorer, int bufferSize)
    {
        this.scorer = scorer;
        docs = new int[bufferSize];
        scores = new float[bufferSize];
    }

    private void Refill(int target)
    {
        bufferLength = 0;
        while (next != DocIdSetIterator.NO_MORE_DOCS && bufferLength == 0)
        {
            int min = Math.Max(target, next);
            int max = min + docs.Length;
            next = scorer.Score(new AnonymousLeafCollector(this), null, min, max);
        }

        i = -1;
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        internal Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            this.pclass.docs[this.pclass.bufferLength] = doc;
            this.pclass.scores[this.pclass.bufferLength] = scorer.Score();
            this.pclass.bufferLength += 1;
        }

        private readonly BulkScorerWrapperScorer pclass;
        public AnonymousLeafCollector(BulkScorerWrapperScorer pclass)
        {
            this.pclass = pclass;
        }
    }

    public override float Score()
    {
        return scores[i];
    }

    public override float GetMaxScore(int upTo)
    {
        return float.PositiveInfinity;
    }

    public override int DocID()
    {
        return doc;
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return new AnonymousDocIdSetIterator(this);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        public override int DocID()
        {
            return this.pclass.doc;
        }

        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int Advance(int target)
        {
            if (this.pclass.bufferLength == 0 || this.pclass.docs[this.pclass.bufferLength - 1] < target)
            {
                this.pclass.Refill(target);
            }

            this.pclass.i = DummyArrays.BinarySearch(this.pclass.docs, this.pclass.i + 1, this.pclass.bufferLength, target);
            if (this.pclass.i < 0)
            {
                this.pclass.i = -1 - this.pclass.i;
            }

            if (this.pclass.i == this.pclass.bufferLength)
            {
                return this.pclass.doc = DocIdSetIterator.NO_MORE_DOCS;
            }

            return this.pclass.doc = this.pclass.docs[this.pclass.i];
        }

        public override long Cost()
        {
            return this.pclass.scorer.Cost();
        }

        private readonly BulkScorerWrapperScorer pclass;
        public AnonymousDocIdSetIterator(BulkScorerWrapperScorer pclass)
        {
            this.pclass = pclass;
        }
    }
}