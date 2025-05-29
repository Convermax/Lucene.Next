using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestThreadedForceMerge : LuceneTestCase
{
    private static Analyzer ANALYZER;
    private static readonly int NUM_THREADS = 3;
    private static readonly int NUM_ITER = 1;
    private static readonly int NUM_ITER2 = 1;
    private volatile bool failed;
    public static void Setup()
    {
        ANALYZER = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
    }

    private void SetFailed()
    {
        failed = true;
    }

    public virtual void RunTest(Random random, Org.Apache.Lucene.Store.Directory directory)
    {
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(ANALYZER).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
        for (int iter = 0; iter < NUM_ITER; iter++)
        {
            int iterFinal = iter;
            ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(1000);
            FieldType customType = new FieldType(StringField.TYPE_STORED);
            customType.SetOmitNorms(true);
            for (int i = 0; i < 200; i++)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(NewField("id", Convert.ToString(i), customType));
                d.Add(NewField("contents", English.IntToEnglish(i), customType));
                writer.AddDocument(d);
            }

            ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(4);
            ThreadWrapper[] threads = new ThreadWrapper[NUM_THREADS];
            for (int i = 0; i < NUM_THREADS; i++)
            {
                int iFinal = i;
                Org.Apache.Lucene.Index.IndexWriter writerFinal = writer;
                threads[i] = new AnonymousThreadWrapper(this, writerFinal, iFinal, iterFinal, customType);
            }

            for (int i = 0; i < NUM_THREADS; i++)
                threads[i].Start();
            for (int i = 0; i < NUM_THREADS; i++)
                threads[i].Join();
            AssertTrue(!failed);
            int expectedDocCount = (int)(((1 + iter) * (200 + 8 * NUM_ITER2 * (NUM_THREADS / 2.0) * (1 + NUM_THREADS))));
            AssertEquals("index=" + writer.SegString() + " numDocs=" + writer.GetDocStats().numDocs + " maxDoc=" + writer.GetDocStats().maxDoc + " config=" + writer.GetConfig(), expectedDocCount, writer.GetDocStats().numDocs);
            AssertEquals("index=" + writer.SegString() + " numDocs=" + writer.GetDocStats().numDocs + " maxDoc=" + writer.GetDocStats().maxDoc + " config=" + writer.GetConfig(), expectedDocCount, writer.GetDocStats().maxDoc);
            writer.Dispose();
            writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(ANALYZER).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(2));
            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(directory);
            AssertEquals("reader=" + reader, 1, reader.Leaves().Count);
            AssertEquals(expectedDocCount, reader.NumDocs());
            reader.Dispose();
        }

        writer.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                for (int j = 0; j < NUM_ITER2; j++)
                {
                    writerFinal.ForceMerge(1, false);
                    for (int k = 0; k < 17 * (1 + iFinal); k++)
                    {
                        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                        d.Add(NewField("id", iterFinal + "_" + iFinal + "_" + j + "_" + k, customType));
                        d.Add(NewField("contents", English.IntToEnglish(iFinal + k), customType));
                        writerFinal.AddDocument(d);
                    }

                    for (int k = 0; k < 9 * (1 + iFinal); k++)
                        writerFinal.DeleteDocuments(new Term("id", iterFinal + "_" + iFinal + "_" + j + "_" + k));
                    writerFinal.ForceMerge(1);
                }
            }
            catch (Exception t)
            {
                this.pclass.SetFailed();
                System.@out.Println(Thread.CurrentThread().GetName() + ": hit exception");
                t.PrintStackTrace(System.@out);
            }
        }

        private readonly TestThreadedForceMerge pclass;
        private readonly Org.Apache.Lucene.Index.IndexWriter writerFinal;
        private readonly int iFinal;
        private readonly int iterFinal;
        private readonly FieldType customType;
        public AnonymousThreadWrapper(TestThreadedForceMerge pclass, Org.Apache.Lucene.Index.IndexWriter writerFinal, int iFinal, int iterFinal, FieldType customType)
        {
            this.pclass = pclass;
            this.writerFinal = writerFinal;
            this.iFinal = iFinal;
            this.iterFinal = iterFinal;
            this.customType = customType;
        }
    }

    /* */
    public virtual void TestThreadedForceMerge()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RunTest(Random(), directory);
        directory.Dispose();
    }
}