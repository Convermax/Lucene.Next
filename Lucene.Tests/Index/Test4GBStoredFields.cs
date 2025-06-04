using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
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

namespace Lucene.Index;
[SuppressCodecs("SimpleText", "Compressing")]
[TimeoutSuite(millis: 4 * TimeUnits.HOUR)]
[Monster("consumes a lot of disk space")]
public class Test4GBStoredFields : LuceneTestCase
{
    public virtual void Test()
    {
        MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), new MMapDirectory(CreateTempDir("4GBStoredFields")));
        dir.SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        iwc.SetRAMBufferSizeMB(256.0);
        iwc.SetMergeScheduler(new ConcurrentMergeScheduler());
        iwc.SetMergePolicy(NewLogMergePolicy(10));
        iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        // TODO: we disable "Compressing" since it likes to pick very extreme values which will be too
        // slow for this test.
        // maybe we should factor out crazy cases to ExtremeCompressing? then annotations can handle
        // this stuff...
        if (Random().NextBoolean())
        {
            iwc.SetCodec(CompressingCodec.ReasonableInstance(Random()));
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        MergePolicy mp = w.GetConfig().GetMergePolicy();
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1024 * 1024 * 1024);
        }

        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType();
        ft.SetStored(true);
        ft.Freeze();
        int valueLength = RandomNumbers.RandomIntBetween(Random(), 1 << 13, 1 << 20);
        byte[] value = new byte[valueLength];
        for (int i = 0; i < valueLength; ++i)
        {
            // random so that even compressing codecs can't compress it
            value[i] = (byte)(Random().NextInt(256));
        }

        Lucene.Document.Field f = new Lucene.Document.Field("fld", value, ft);
        doc.Add(f);
        int numDocs = (int)(((1L << 32) / valueLength + 100));
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(doc);
            if (VERBOSE && i % (numDocs / 10) == 0)
            {
                DummySystem.@out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        if (VERBOSE)
        {
            bool found = false;
            foreach (string file in dir.ListAll())
            {
                if (file.EndsWith(".fdt"))
                {
                    long fileLength = dir.FileLength(file);
                    if (fileLength >= 1L << 32)
                    {
                        found = true;
                    }

                    DummySystem.@out.Println("File length of " + file + " : " + fileLength);
                }
            }

            if (!found)
            {
                DummySystem.@out.Println("No .fdt file larger than 4GB, test bug?");
            }
        }

        Lucene.Index.DirectoryReader rd = DirectoryReader.Open(dir);
        Lucene.Document.Document sd = rd.StoredFields().Document(numDocs - 1);
        AssertNotNull(sd);
        AssertEquals(1, sd.GetFields().Count);
        BytesRef valueRef = sd.GetBinaryValue("fld");
        AssertNotNull(valueRef);
        AssertEquals(new BytesRef(value), valueRef);
        rd.Dispose();
        dir.Dispose();
    }
}