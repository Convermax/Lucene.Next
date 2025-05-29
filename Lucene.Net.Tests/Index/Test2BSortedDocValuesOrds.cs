using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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

namespace Org.Apache.Lucene.Index;
[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 80 * TimeUnits.HOUR)]
[Monster("Takes ~ 6 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BSortedDocValuesOrds : LuceneTestCase
{
    // indexes int.MaxValue docs with a fixed binary field
    public virtual void Test2BOrds()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BOrds"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        byte[] bytes = new byte[4];
        BytesRef data = new BytesRef(bytes);
        SortedDocValuesField dvField = new SortedDocValuesField("dv", data);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            bytes[0] = (byte)((i >> 24));
            bytes[1] = (byte)((i >> 16));
            bytes[2] = (byte)((i >> 8));
            bytes[3] = (byte)(i);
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
        int counter = 0;
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            SortedDocValues dv = DocValues.GetSorted(reader, "dv");
            for (int i = 0; i < reader.MaxDoc(); i++)
            {
                AssertEquals(i, dv.NextDoc());
                bytes[0] = (byte)((counter >> 24));
                bytes[1] = (byte)((counter >> 16));
                bytes[2] = (byte)((counter >> 8));
                bytes[3] = (byte)(counter);
                counter++;
                BytesRef term = dv.LookupOrd(dv.OrdValue());
                AssertEquals(data, term);
            }
        }

        r.Dispose();
        dir.Dispose();
    } // TODO: variable
}