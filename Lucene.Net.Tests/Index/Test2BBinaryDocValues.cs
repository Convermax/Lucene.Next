using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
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
[Monster("takes ~ 6 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed.")]
public class Test2BBinaryDocValues : LuceneTestCase
{
    // indexes IndexWriter.MAX_DOCS docs with a fixed binary field
    public virtual void TestFixedBinary()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BFixedBinary"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        byte[] bytes = new byte[4];
        BytesRef data = new BytesRef(bytes);
        BinaryDocValuesField dvField = new BinaryDocValuesField("dv", data);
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
        int expectedValue = 0;
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            BinaryDocValues dv = reader.GetBinaryDocValues("dv");
            for (int i = 0; i < reader.MaxDoc(); i++)
            {
                bytes[0] = (byte)((expectedValue >> 24));
                bytes[1] = (byte)((expectedValue >> 16));
                bytes[2] = (byte)((expectedValue >> 8));
                bytes[3] = (byte)(expectedValue);
                AssertEquals(i, dv.NextDoc());
                BytesRef term = dv.BinaryValue();
                AssertEquals(data, term);
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    // indexes IndexWriter.MAX_DOCS docs with a variable binary field
    public virtual void TestVariableBinary()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BVariableBinary"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        byte[] bytes = new byte[4];
        ByteArrayDataOutput encoder = new ByteArrayDataOutput(bytes);
        BytesRef data = new BytesRef(bytes);
        BinaryDocValuesField dvField = new BinaryDocValuesField("dv", data);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            encoder.Reset(bytes);
            // 1, 2, or 3 bytes
            encoder.WriteVInt(i % 65535);
            data.length = encoder.GetPosition();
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
        int expectedValue = 0;
        ByteArrayDataInput input = new ByteArrayDataInput();
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            BinaryDocValues dv = reader.GetBinaryDocValues("dv");
            for (int i = 0; i < reader.MaxDoc(); i++)
            {
                AssertEquals(i, dv.NextDoc());
                BytesRef term = dv.BinaryValue();
                input.Reset(term.bytes, term.offset, term.length);
                AssertEquals(expectedValue % 65535, input.ReadVInt());
                AssertTrue(input.Eof());
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}