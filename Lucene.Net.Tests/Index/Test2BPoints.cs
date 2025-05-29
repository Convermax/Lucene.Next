using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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

namespace Org.Apache.Lucene.Index;
[SuppressCodecs("SimpleText", "Direct", "Compressing")]
[TimeoutSuite(millis: int.MaxValue)]
[Monster("takes at least 4 hours and consumes many GB of temp disk space")]
public class Test2BPoints : LuceneTestCase
{
    public virtual void Test1D()
    {
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir("2BPoints1D"));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCodec(GetCodec()).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        ((ConcurrentMergeScheduler)(iwc.GetMergeScheduler())).SetMaxMergesAndThreads(6, 3);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        MergePolicy mp = w.GetConfig().GetMergePolicy();
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1024 * 1024 * 1024);
        }

        int numDocs = (int.MaxValue / 26) + 1;
        int counter = 0;
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int j = 0; j < 26; j++)
            {
                long x = (((long)(Random().NextInt()) << 32)) | (long)(counter);
                doc.Add(new LongPoint("long", x));
                counter++;
            }

            w.AddDocument(doc);
            if (VERBOSE && i % 100000 == 0)
            {
                System.@out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(numDocs, s.Count(LongPoint.NewRangeQuery("long", long.MinValue, long.MaxValue)));
        AssertTrue(r.Leaves()[0].Reader().GetPointValues("long").Count() > int.MaxValue);
        r.Dispose();
        w.Dispose();
        System.@out.Println("TEST: now CheckIndex");
        TestUtil.CheckIndex(dir);
        dir.Dispose();
    }

    public virtual void Test2D()
    {
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir("2BPoints2D"));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCodec(GetCodec()).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        ((ConcurrentMergeScheduler)(iwc.GetMergeScheduler())).SetMaxMergesAndThreads(6, 3);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        MergePolicy mp = w.GetConfig().GetMergePolicy();
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1024 * 1024 * 1024);
        }

        int numDocs = (int.MaxValue / 26) + 1;
        int counter = 0;
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int j = 0; j < 26; j++)
            {
                long x = (((long)(Random().NextInt()) << 32)) | (long)(counter);
                long y = (((long)(Random().NextInt()) << 32)) | (long)(Random().NextInt());
                doc.Add(new LongPoint("long", x, y));
                counter++;
            }

            w.AddDocument(doc);
            if (VERBOSE && i % 100000 == 0)
            {
                System.@out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(numDocs, s.Count(LongPoint.NewRangeQuery("long", new long[] { long.MinValue, long.MinValue }, new long[] { long.MaxValue, long.MaxValue })));
        AssertTrue(r.Leaves()[0].Reader().GetPointValues("long").Count() > int.MaxValue);
        r.Dispose();
        w.Dispose();
        System.@out.Println("TEST: now CheckIndex");
        TestUtil.CheckIndex(dir);
        dir.Dispose();
    }

    private static Codec GetCodec()
    {
        return Codec.GetDefault();
    }
}
