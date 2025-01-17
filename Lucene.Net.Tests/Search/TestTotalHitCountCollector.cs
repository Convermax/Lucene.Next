using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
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
public class TestTotalHitCountCollector : LuceneTestCase
{
    public virtual void TestBasics()
    {
        Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("string", "a" + i, Field.Store.NO));
            doc.Add(new StringField("string", "b" + i, Field.Store.NO));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        Concurrency concurrency = RandomizedTest.RandomFrom(Enum.GetValues<Concurrency>());
        IndexSearcher searcher = NewSearcher(reader, true, true, concurrency);
        TotalHitCountCollectorManager collectorManager = new TotalHitCountCollectorManager(searcher.GetSlices());
        int totalHits = searcher.Search(MatchAllDocsQuery.INSTANCE, collectorManager);
        AssertEquals(5, totalHits);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "a1")), Occur.SHOULD).Add(new TermQuery(new Term("string", "b3")), Occur.SHOULD).Build();
        totalHits = searcher.Search(query, collectorManager);
        AssertEquals(2, totalHits);
        reader.Dispose();
        indexStore.Dispose();
    }
}