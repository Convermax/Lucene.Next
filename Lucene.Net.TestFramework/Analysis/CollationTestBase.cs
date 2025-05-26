using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public abstract class CollationTestBase : LuceneTestCase
{
    protected string firstRangeBeginningOriginal = "د";
    protected string firstRangeEndOriginal = "ژ";
    protected string secondRangeBeginningOriginal = "س";
    protected string secondRangeEndOriginal = "ظ";
    public virtual void TestFarsiRangeFilterCollating(Analyzer analyzer, BytesRef firstBeg, BytesRef firstEnd, BytesRef secondBeg, BytesRef secondEnd)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("content", "ساب", Field.Store.YES));
        doc.Add(new StringField("body", "body", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new TermQuery(new Term("body", "body"));
        // Unicode order would include U+0633 in [ U+062F - U+0698 ], but Farsi
        // orders the U+0698 character before the U+0633 character, so the single
        // index Term below should NOT be returned by a TermRangeFilter with a Farsi
        // Collator (or an Arabic one for the case when Farsi searcher not
        // supported).
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(query, Occur.MUST);
        bq.Add(new TermRangeQuery("content", firstBeg, firstEnd, true, true), Occur.FILTER);
        ScoreDoc[] result = searcher.Search(bq.Build(), 1).scoreDocs;
        AssertEquals("The index Term should not be included.", 0, result.Length);
        bq = new BooleanQuery.Builder();
        bq.Add(query, Occur.MUST);
        bq.Add(new TermRangeQuery("content", secondBeg, secondEnd, true, true), Occur.FILTER);
        result = searcher.Search(bq.Build(), 1).scoreDocs;
        AssertEquals("The index Term should be included.", 1, result.Length);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFarsiRangeQueryCollating(Analyzer analyzer, BytesRef firstBeg, BytesRef firstEnd, BytesRef secondBeg, BytesRef secondEnd)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // Unicode order would include U+0633 in [ U+062F - U+0698 ], but Farsi
        // orders the U+0698 character before the U+0633 character, so the single
        // index Term below should NOT be returned by a TermRangeQuery with a Farsi
        // Collator (or an Arabic one for the case when Farsi is not supported).
        doc.Add(new TextField("content", "ساب", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new TermRangeQuery("content", firstBeg, firstEnd, true, true);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("The index Term should not be included.", 0, hits.Length);
        query = new TermRangeQuery("content", secondBeg, secondEnd, true, true);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("The index Term should be included.", 1, hits.Length);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFarsiTermRangeQuery(Analyzer analyzer, BytesRef firstBeg, BytesRef firstEnd, BytesRef secondBeg, BytesRef secondEnd)
    {
        Org.Apache.Lucene.Store.Directory farsiIndex = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(farsiIndex, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("content", "ساب", Field.Store.YES));
        doc.Add(new StringField("body", "body", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(farsiIndex);
        IndexSearcher search = NewSearcher(reader);
        // Unicode order would include U+0633 in [ U+062F - U+0698 ], but Farsi
        // orders the U+0698 character before the U+0633 character, so the single
        // index Term below should NOT be returned by a TermRangeQuery
        // with a Farsi Collator (or an Arabic one for the case when Farsi is
        // not supported).
        Query csrq = new TermRangeQuery("content", firstBeg, firstEnd, true, true);
        ScoreDoc[] result = search.Search(csrq, 1000).scoreDocs;
        AssertEquals("The index Term should not be included.", 0, result.Length);
        csrq = new TermRangeQuery("content", secondBeg, secondEnd, true, true);
        result = search.Search(csrq, 1000).scoreDocs;
        AssertEquals("The index Term should be included.", 1, result.Length);
        reader.Dispose();
        farsiIndex.Dispose();
    }

    public virtual void AssertThreadSafe(Analyzer analyzer)
    {
        int numTestPoints = 100;
        int numThreads = TestUtil.NextInt(Random(), 3, 5);
        Dictionary<string, BytesRef> map = new Dictionary();
        for (int i = 0; i < numTestPoints; i++)
        {
            string term = TestUtil.RandomSimpleString(Random());
            using (TokenStream ts = analyzer.TokenStream("fake", term))
            {
                TermToBytesRefAttribute termAtt = ts.AddAttribute(typeof(TermToBytesRefAttribute));
                ts.Reset();
                AssertTrue(ts.IncrementToken());
                // ensure we make a copy of the actual bytes too
                map.Put(term, BytesRef.DeepCopyOf(termAtt.GetBytesRef()));
                AssertFalse(ts.IncrementToken());
                ts.End();
            }
        }

        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int i = 0; i < numThreads; i++)
        {
            threads[i] = new AnonymousThreadWrapper(map, analyzer);
        }

        for (int i = 0; i < numThreads; i++)
        {
            threads[i].Start();
        }

        for (int i = 0; i < numThreads; i++)
        {
            threads[i].Join();
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                foreach (KeyValuePair<string, BytesRef> mapping in map.EntrySet())
                {
                    string term = mapping.GetKey();
                    BytesRef expected = mapping.GetValue();
                    using (TokenStream ts = analyzer.TokenStream("fake", term))
                    {
                        TermToBytesRefAttribute termAtt = ts.AddAttribute(typeof(TermToBytesRefAttribute));
                        ts.Reset();
                        AssertTrue(ts.IncrementToken());
                        AssertEquals(expected, termAtt.GetBytesRef());
                        AssertFalse(ts.IncrementToken());
                        ts.End();
                    }
                }
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
            }
        }

        private readonly Dictionary<string, BytesRef> map;
        private readonly Analyzer analyzer;
        public AnonymousThreadWrapper(Dictionary<string, BytesRef> map, Analyzer analyzer)
        {
            this.map = map;
            this.analyzer = analyzer;
        }
    }
}