using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
[SuppressFileSystems("ExtrasFS")]
public class TestAllFilesDetectTruncation : LuceneTestCase
{
    public virtual void Test()
    {
        DoTest(false);
    }

    public virtual void TestCFS()
    {
        DoTest(true);
    }

    private void DoTest(bool cfs)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetCodec(TestUtil.GetDefaultCodec());
        // Disable CFS 80% of the time so we can truncate individual files, but the other 20% of the
        // time we test truncation of .cfs/.cfe too:
        if (cfs == false)
        {
            conf.SetUseCompoundFile(false);
            conf.GetMergePolicy().SetNoCFSRatio(0.0);
        }

        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType textWithTermVectorsType = new FieldType(TextField.TYPE_STORED);
        textWithTermVectorsType.SetStoreTermVectors(true);
        Org.Apache.Lucene.Document.Field text = new Org.Apache.Lucene.Document.Field("text", "", textWithTermVectorsType);
        doc.Add(text);
        Org.Apache.Lucene.Document.Field termString = new StringField("string", "", Store.YES);
        doc.Add(termString);
        Org.Apache.Lucene.Document.Field dvString = new SortedDocValuesField("string", new BytesRef());
        doc.Add(dvString);
        Org.Apache.Lucene.Document.Field pointNumber = new LongPoint("long", 0L);
        doc.Add(pointNumber);
        Org.Apache.Lucene.Document.Field dvNumber = new NumericDocValuesField("long", 0L);
        doc.Add(dvNumber);
        KnnFloatVectorField vector = new KnnFloatVectorField("vector", new float[16]);
        doc.Add(vector);
        for (int i = 0; i < 100; i++)
        {
            text.SetStringValue(TestUtil.RandomAnalysisString(Random(), 20, true));
            string randomString = TestUtil.RandomSimpleString(Random(), 5);
            termString.SetStringValue(randomString);
            dvString.SetBytesValue(new BytesRef(randomString));
            long number = Random().NextInt(10);
            pointNumber.SetLongValue(number);
            dvNumber.SetLongValue(number);
            DummyArrays.Fill(vector.VectorValue(), i % 4);
            riw.AddDocument(doc);
        }

        if (TEST_NIGHTLY == false)
        {
            riw.ForceMerge(1);
        }

        riw.DeleteDocuments(LongPoint.NewRangeQuery("long", 0, 2));
        riw.Dispose();
        CheckTruncation(dir);
        dir.Dispose();
    }

    private void CheckTruncation(Org.Apache.Lucene.Store.Directory dir)
    {
        foreach (string name in dir.ListAll())
        {
            if (name.Equals(IndexWriter.WRITE_LOCK_NAME) == false)
            {
                TruncateOneFile(dir, name);
            }
        }
    }

    private void TruncateOneFile(Org.Apache.Lucene.Store.Directory dir, string victim)
    {
        using (BaseDirectoryWrapper dirCopy = NewDirectory())
        {
            dirCopy.SetCheckIndexOnClose(false);
            long victimLength = dir.FileLength(victim);
            int lostBytes = TestUtil.NextInt(Random(), 1, (int)(Math.Min(100, victimLength)));
            if (!(victimLength > 0))
                Debug.Fail("victimLength>0");
            if (VERBOSE)
            {
                System.@out.Println("TEST: now truncate file " + victim + " by removing " + lostBytes + " of " + victimLength + " bytes");
            }

            foreach (string name in dir.ListAll())
            {
                if (name.Equals(victim) == false)
                {
                    dirCopy.CopyFrom(dir, name, name, IOContext.DEFAULT);
                }
                else
                {
                    using (Org.Apache.Lucene.Store.ChecksumIndexInput @in = dir.OpenChecksumInput(name))
                    {
                        try
                        {
                            CodecUtil.CheckFooter(@in);
                            // In some rare cases, the codec footer would still appear as correct even though the
                            // file has been truncated. We just skip the test is this rare case.
                            return;
                        }
                        catch (Org.Apache.Lucene.Index.CorruptIndexException e)
                        {
                        }
                    }

                    using (Org.Apache.Lucene.Store.IndexOutput @out = dirCopy.CreateOutput(name, IOContext.DEFAULT))
                    using (IndexInput @in = dir.OpenInput(name, IOContext.READONCE))
                    {
                        @out.CopyBytes(@in, victimLength - lostBytes);
                    }
                }

                dirCopy.Sync(Collections.Singleton(name));
            }

            // There needs to be an exception thrown, but we don't care about its type, it's too heroic to
            // ensure that a specific exception type gets throws upon opening an index.
            // NOTE: we .close so that if the test fails (truncation not detected) we don't also get all
            // these confusing errors about open files:
            ExpectThrows(typeof(Exception), (() => DirectoryReader.Open(dirCopy).Dispose()));
            // CheckIndex should also fail:
            ExpectThrows(typeof(Exception), (() => TestUtil.CheckIndex(dirCopy, CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS, true, true, null)));
        }
    }
}