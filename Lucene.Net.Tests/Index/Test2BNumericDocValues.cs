using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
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
[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 8 * TimeUnits.HOUR)]
[Monster("takes ~ 2 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BNumericDocValues : LuceneTestCase
{
    // indexes IndexWriter.MAX_DOCS docs with an increasing dv field
    public virtual void TestNumerics()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BNumerics"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        NumericDocValuesField dvField = new NumericDocValuesField("dv", 0);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            dvField.SetLongValue(i);
            w.AddDocument(doc);
            if (i % 100000 == 0)
            {
                System.@out.Println("indexed: " + i);
                System.@out.Flush();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        System.@out.Println("verifying...");
        System.@out.Flush();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        long expectedValue = 0;
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            NumericDocValues dv = reader.GetNumericDocValues("dv");
            for (int i = 0; i < reader.MaxDoc(); i++)
            {
                AssertEquals(i, dv.NextDoc());
                AssertEquals(expectedValue, dv.LongValue());
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}