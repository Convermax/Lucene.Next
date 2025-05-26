using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestTimeLimitingBulkScorer : LuceneTestCase
{
    public virtual void TestTimeLimitingBulkScorer()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int n = 10000;
        for (int i = 0; i < n; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(NewTextField("default", "ones ", Field.Store.YES));
            writer.AddDocument(d);
        }

        writer.ForceMerge(1);
        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader directoryReader;
        IndexSearcher searcher;
        TopDocs top;
        ScoreDoc[] hits = null;
        Query query = new TermQuery(new Term("default", "ones"));
        directoryReader = DirectoryReader.Open(directory);
        searcher = new IndexSearcher(directoryReader);
        searcher.SetTimeout(CountingQueryTimeout(10));
        top = searcher.Search(query, n);
        hits = top.scoreDocs;
        AssertTrue("Partial result and is aborted is true", hits.Length > 0 && hits.Length < n && searcher.TimedOut());
        directoryReader.Dispose();
        directory.Dispose();
    }

    public virtual void TestExponentialRate()
    {
        int MAX_DOCS = DocIdSetIterator.NO_MORE_DOCS - 1;
        var bulkScorer = new AnonymousBulkScorer(MAX_DOCS);
        var scorer = new TimeLimitingBulkScorer(bulkScorer, new QueryTimeoutImpl(-1));
        scorer.Score(DummyCollector(), new Bits.MatchAllBits(int.MaxValue), 0, MAX_DOCS);
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        internal int expectedInterval = TimeLimitingBulkScorer.INTERVAL;
        internal int lastMax = 0;
        internal int lastInterval = 0;
        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            var difference = max - min;
            // the rate shouldn't overflow - only increase or remain equal
            AssertTrue("Rate should only go up", difference >= lastInterval);
            // make sure no documents end up being skipped
            AssertTrue("Documents skipped", lastMax == min);
            // the difference should be exactly the step except the last run where the difference is
            // smaller since there are not enough docs
            AssertTrue("Incorrect rate encountered", max == MAX_DOCS ? expectedInterval >= difference : expectedInterval == difference);
            lastMax = max;
            lastInterval = difference;
            // use integer sum since the exponential growth formula yields different result due to
            // rounding
            expectedInterval = expectedInterval + expectedInterval / 2;
            // overflow - stop at the previous one
            if (expectedInterval < 0)
            {
                expectedInterval = lastInterval;
            }

            return max;
        }

        public override long Cost()
        {
            return 1;
        }

        private readonly int MAX_DOCS;
        public AnonymousBulkScorer(int MAX_DOCS)
        {
            this.MAX_DOCS = MAX_DOCS;
        }
    }

    private static QueryTimeout CountingQueryTimeout(int timeallowed)
    {
        return new AnonymousQueryTimeout(timeallowed);
    }

    private sealed class AnonymousQueryTimeout : QueryTimeout
    {
        internal int counter = 0;
        public bool ShouldExit()
        {
            counter++;
            if (counter == timeallowed)
            {
                return true;
            }

            return false;
        }

        private readonly int timeallowed;
        public AnonymousQueryTimeout(int timeallowed)
        {
            this.timeallowed = timeallowed;
        }
    }

    private static LeafCollector DummyCollector()
    {
        return new AnonymousSimpleCollector();
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE_NO_SCORES;
        }

        public override void Collect(int doc)
        {
        }
    }
}