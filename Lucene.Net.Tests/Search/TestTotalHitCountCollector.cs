using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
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
public class TestTotalHitCountCollector : LuceneTestCase
{
    public virtual void TestBasics()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < 5; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("string", "a" + i, Field.Store.NO));
            doc.Add(new StringField("string", "b" + i, Field.Store.NO));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        Concurrency concurrency = RandomizedTest.RandomFrom(Concurrency.Values());
        IndexSearcher searcher = NewSearcher(reader, true, true, concurrency);
        TotalHitCountCollectorManager collectorManager = new TotalHitCountCollectorManager(searcher.GetSlices());
        int totalHits = searcher.Search(new MatchAllDocsQuery(), collectorManager);
        AssertEquals(5, totalHits);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "a1")), Occur.SHOULD).Add(new TermQuery(new Term("string", "b3")), Occur.SHOULD).Build();
        totalHits = searcher.Search(query, collectorManager);
        AssertEquals(2, totalHits);
        reader.Dispose();
        indexStore.Dispose();
    }
}