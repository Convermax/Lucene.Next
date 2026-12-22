using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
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
public class TestScoreCachingWrappingScorer : LuceneTestCase
{
    private sealed class SimpleScorer : Scorer
    {
        private int idx = 0;
        private int doc = -1;
        public override float Score()
        {
            // advance idx on purpose, so that consecutive calls to score will get
            // different results. This is to emulate computation of a score. If
            // ScoreCachingWrappingScorer is used, this should not be called more than
            // once per document.
            return idx == scores.Length ? float.NaN : scores[idx++];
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
                return ++this.pclass.doc < scores.Length ? this.pclass.doc : NO_MORE_DOCS;
            }

            public override int Advance(int target)
            {
                this.pclass.doc = target;
                return this.pclass.doc < scores.Length ? this.pclass.doc : NO_MORE_DOCS;
            }

            public override long Cost()
            {
                return scores.Length;
            }

            private readonly SimpleScorer pclass;
            public AnonymousDocIdSetIterator(SimpleScorer pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    private sealed class ScoreCachingCollector : Collector
    {
        private int idx = 0;
        private Scorable scorer;
        internal float[] mscores;
        public ScoreCachingCollector(int numToCollect)
        {
            mscores = new float[numToCollect];
        }

        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return ScoreCachingWrappingScorer.Wrap(new AnonymousLeafCollector(this));
        }

        private sealed class AnonymousLeafCollector : LeafCollector
        {
            public AnonymousLeafCollector(ScoreCachingCollector pclass)
            {
                this.pclass = pclass;
            }

            public void SetScorer(Scorable scorer)
            {
                this.pclass.scorer = scorer;
            }

            public void Collect(int doc)
            {
                // just a sanity check to avoid IOOB.
                if (this.pclass.idx == this.pclass.mscores.Length)
                {
                    return;
                }

                this.pclass.// just call score() a couple of times and record the score.
                mscores[this.pclass.idx] = this.pclass.scorer.Score();
                this.pclass.mscores[this.pclass.idx] = this.pclass.scorer.Score();
                this.pclass.mscores[this.pclass.idx] = this.pclass.scorer.Score();
                ++this.pclass.idx;
            }
            private readonly ScoreCachingCollector pclass;
        }

        public ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }

    }

    private static readonly float[] scores = new float[]
    {
        0.7767749F,
        1.7839992F,
        8.9925785F,
        7.9608946F,
        0.07948637F,
        2.6356435F,
        7.4950366F,
        7.1490803F,
        8.108544F,
        4.961808F,
        2.2423935F,
        7.285586F,
        4.6699767F
    };
    public virtual void TestGetScores()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        writer.Commit();
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        Scorer s = new SimpleScorer();
        ScoreCachingCollector scc = new ScoreCachingCollector(scores.Length);
        LeafCollector lc = scc.GetLeafCollector(null);
        lc.SetScorer(s);
        // We need to iterate on the scorer so that its doc() advances.
        int doc;
        while ((doc = s.GetEnumerator().NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            lc.Collect(doc);
        }

        for (int i = 0; i < scores.Length; i++)
        {
            AssertEquals(scores[i], scc.mscores[i], 0F);
        }

        ir.Dispose();
        directory.Dispose();
    }
}