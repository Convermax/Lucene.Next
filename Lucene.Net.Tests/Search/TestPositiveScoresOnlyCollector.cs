using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestPositiveScoresOnlyCollector : LuceneTestCase
{
    private sealed class SimpleScorer : Scorer
    {
        private int idx = -1;
        public override float Score()
        {
            return idx == scores.Length ? Float.NaN : scores[idx];
        }

        public override float GetMaxScore(int upTo)
        {
            return Float.POSITIVE_INFINITY;
        }

        public override int DocID()
        {
            return idx;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            public override int DocID()
            {
                return this.pclass.idx;
            }

            public override int NextDoc()
            {
                return ++this.pclass.idx != scores.Length ? this.pclass.idx : NO_MORE_DOCS;
            }

            public override int Advance(int target)
            {
                this.pclass.idx = target;
                return this.pclass.idx < scores.Length ? this.pclass.idx : NO_MORE_DOCS;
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

    // The scores must have positive as well as negative values
    private static readonly float[] scores = new float[]
    {
        0.7767749F,
        -1.7839992F,
        8.9925785F,
        7.9608946F,
        -0.07948637F,
        2.6356435F,
        7.4950366F,
        7.1490803F,
        -8.108544F,
        4.961808F,
        2.2423935F,
        -7.285586F,
        4.6699767F
    };
    public virtual void TestNegativeScores()
    {
        int numPositiveScores = 0;
        for (int i = 0; i < scores.Length; i++)
        {
            if (scores[i] > 0)
            {
                ++numPositiveScores;
            }
        }

        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        Scorer s = new SimpleScorer();
        TopDocsCollector<ScoreDoc> tdc = new TopScoreDocCollectorManager(scores.Length, null, int.MaxValue, false).NewCollector();
        Collector c = new PositiveScoresOnlyCollector(tdc);
        LeafCollector ac = c.GetLeafCollector(ir.Leaves()[0]);
        ac.SetScorer(s);
        while (s.GetEnumerator().NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            ac.Collect(0);
        }

        TopDocs td = tdc.TopDocs();
        ScoreDoc[] sd = td.scoreDocs;
        AssertEquals(numPositiveScores, td.totalHits.Value());
        for (int i = 0; i < sd.Length; i++)
        {
            AssertTrue("only positive scores should return: " + sd[i].score, sd[i].score > 0);
        }

        ir.Dispose();
        directory.Dispose();
    }
}