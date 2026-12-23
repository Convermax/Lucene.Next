using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Index;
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
public class TestCachingCollectorManager : LuceneTestCase
{
    public virtual void TestCacheOverflow()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < AtLeast(10); i++)
        {
            iw.AddDocument(new Lucene.Document.Document());
        }

        IndexSearcher searcher = NewSearcher(iw.GetReader());
        iw.Dispose();

        CachingCollectorManager<TopScoreDocCollector, TopDocs> caching = new CachingCollectorManager<TopScoreDocCollector, TopDocs>(new TopScoreDocCollectorManager(10, int.MaxValue), false, null, 0);

        searcher.Search(MatchAllDocsQuery.INSTANCE, caching);
        AssertFalse(caching.IsCached());
        AssertThrows(typeof(InvalidOperationException), () => caching.Replay(new TopScoreDocCollectorManager(10, int.MaxValue)));

        searcher.GetIndexReader().Dispose();
        dir.Dispose();
    }

    public virtual void TestNotCachedBeforeSearch()
    {
        CachingCollectorManager<TopScoreDocCollector, TopDocs> caching = new CachingCollectorManager<TopScoreDocCollector, TopDocs>(new TopScoreDocCollectorManager(10, int.MaxValue), false, null, int.MaxValue);
        AssertFalse(caching.IsCached());

        AssertThrows(typeof(InvalidOperationException), () => caching.Replay(new TopScoreDocCollectorManager(10, int.MaxValue)));
    }

    public virtual void TestBasic()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 10; i++)
        {
            iw.AddDocument(new Lucene.Document.Document());
        }

        IndexSearcher searcher = NewSearcher(iw.GetReader());
        iw.Dispose();

        CachingCollectorManager<TopScoreDocCollector, TopDocs> caching = new CachingCollectorManager<TopScoreDocCollector, TopDocs>(new TopScoreDocCollectorManager(10, int.MaxValue), true, null, int.MaxValue);

        TopDocs firstResult = searcher.Search(MatchAllDocsQuery.INSTANCE, caching);
        AssertTrue(caching.IsCached());
        AssertEquals(10, firstResult.totalHits.value);

        TopDocs replayResult = caching.Replay(new TopScoreDocCollectorManager(10, int.MaxValue));
        AssertEquals(firstResult.totalHits.value, replayResult.totalHits.value);
        AssertEquals(firstResult.scoreDocs.Length, replayResult.scoreDocs.Length);

        searcher.GetIndexReader().Dispose();
        dir.Dispose();
    }

    public virtual void TestConstructor()
    {
        AssertThrows(typeof(ArgumentException), () => new CachingCollectorManager<TopScoreDocCollector, TopDocs>(new TopScoreDocCollectorManager(10, int.MaxValue), false, null, null));

        AssertThrows(typeof(ArgumentException), () => new CachingCollectorManager<TopScoreDocCollector, TopDocs>(new TopScoreDocCollectorManager(10, int.MaxValue), false, 1.0, 1));
    }
}
