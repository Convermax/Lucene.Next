using Lucene.Analysis;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using static Lucene.Tests.Store.MockDirectoryWrapper;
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
using Failure = Lucene.Tests.Store.MockDirectoryWrapper.Failure;

namespace Lucene.Index;
[SuppressCodecs("SimpleText")]
public class TestIndexWriterOnError : LuceneTestCase
{
    // just one thread, serial merge policy, hopefully debuggable
    private void DoTest(MockDirectoryWrapper.Failure failOn)
    {
        // log all exceptions we hit, in case we fail (for debugging)
        System.IO.MemoryStream exceptionLog = new System.IO.MemoryStream();
        System.IO.StreamWriter exceptionStream = new System.IO.StreamWriter(exceptionLog, Encoding.UTF8);
        exceptionStream.AutoFlush = true;
        int analyzerSeed = Random().NextInt();
        Analyzer analyzer = new AnonymousAnalyzer(analyzerSeed);
        MockDirectoryWrapper dir = null;
        int numIterations = TEST_NIGHTLY ? AtLeast(100) : AtLeast(5);
            for (int iter = 0; iter < numIterations; iter++)
            {
                try
                {
                    // close from last run
                    if (dir != null)
                    {
                        dir.Dispose();
                    }

                    // disable slow things: we don't rely upon sleeps here.
                    dir = NewMockDirectory();
                    dir.SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
                    dir.SetUseSlowOpenClosers(false);
                    Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
                    // just for now, try to keep this test reproducible
                    conf.SetMergeScheduler(new SerialMergeScheduler());
                    // test never makes it this far...
                    int numDocs = AtLeast(2000);
                    Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, conf);
                    // ensure there is always a commit
                    iw.Commit();
                    dir.FailOn(failOn);
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.NO));
                        doc.Add(new NumericDocValuesField("dv", i));
                        doc.Add(new BinaryDocValuesField("dv2", new BytesRef(Convert.ToString(i))));
                        doc.Add(new SortedDocValuesField("dv3", new BytesRef(Convert.ToString(i))));
                        doc.Add(new SortedSetDocValuesField("dv4", new BytesRef(Convert.ToString(i))));
                        doc.Add(new SortedSetDocValuesField("dv4", new BytesRef(Convert.ToString(i - 1))));
                        doc.Add(new SortedNumericDocValuesField("dv5", i));
                        doc.Add(new SortedNumericDocValuesField("dv5", i - 1));
                        doc.Add(NewTextField("text1", TestUtil.RandomAnalysisString(Random(), 20, true), Field.Store.NO));
                        // ensure we store something
                        doc.Add(new StoredField("stored1", "foo"));
                        doc.Add(new StoredField("stored1", "bar"));
                        // ensure we get some payloads
                        doc.Add(NewTextField("text_payloads", TestUtil.RandomAnalysisString(Random(), 6, true), Field.Store.NO));
                        // ensure we get some vectors
                        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
                        ft.SetStoreTermVectors(true);
                        doc.Add(NewField("text_vectors", TestUtil.RandomAnalysisString(Random(), 6, true), ft));
                        doc.Add(new IntPoint("point", Random().NextInt()));
                        doc.Add(new IntPoint("point2d", Random().NextInt(), Random().NextInt()));
                        if (Random().NextInt(10) > 0)
                        {
                            // single doc
                            try
                            {
                                iw.AddDocument(doc);
                                // we made it, sometimes delete our doc, or update a dv
                                int thingToDo = Random().NextInt(4);
                                if (thingToDo == 0)
                                {
                                    iw.DeleteDocuments(new Term("id", Convert.ToString(i)));
                                }
                                else if (thingToDo == 1)
                                {
                                    iw.UpdateNumericDocValue(new Term("id", Convert.ToString(i)), "dv", i + 1L);
                                }
                                else if (thingToDo == 2)
                                {
                                    iw.UpdateBinaryDocValue(new Term("id", Convert.ToString(i)), "dv2", new BytesRef(Convert.ToString(i + 1)));
                                }
                            }
                            catch (Exception disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                goto continueStartOver;
                            }
                        }
                        else
                        {
                            // block docs
                            Lucene.Document.Document doc2 = new Lucene.Document.Document();
                            doc2.Add(NewStringField("id", Convert.ToString(-i), Field.Store.NO));
                            doc2.Add(NewTextField("text1", TestUtil.RandomAnalysisString(Random(), 20, true), Field.Store.NO));
                            doc2.Add(new StoredField("stored1", "foo"));
                            doc2.Add(new StoredField("stored1", "bar"));
                            doc2.Add(NewField("text_vectors", TestUtil.RandomAnalysisString(Random(), 6, true), ft));
                            try
                            {
                                iw.AddDocuments(DummyArrays.AsList(doc, doc2));
                                // we made it, sometimes delete our docs
                                if (Random().NextBoolean())
                                {
                                    iw.DeleteDocuments(new Term("id", Convert.ToString(i)), new Term("id", Convert.ToString(-i)));
                                }
                            }
                            catch (Exception disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                goto continueStartOver;
                            }
                        }

                        if (Random().NextInt(10) == 0)
                        {
                            // trigger flush:
                            try
                            {
                                if (Random().NextBoolean())
                                {
                                    Lucene.Index.DirectoryReader ir = null;
                                    try
                                    {
                                        ir = DirectoryReader.Open(iw, Random().NextBoolean(), false);
                                        TestUtil.CheckReader(ir);
                                    }
                                    finally
                                    {
                                        IOUtils.CloseWhileHandlingException(ir);
                                    }
                                }
                                else
                                {
                                    iw.Commit();
                                }

                                if (DirectoryReader.IndexExists(dir))
                                {
                                    TestUtil.CheckIndex(dir);
                                }
                            }
                            catch (Exception disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                goto continueStartOver;
                            }
                        }
                    }

                    try
                    {
                        iw.Dispose();
                    }
                    catch (Exception disaster)
                    {
                        GetTragedy(disaster, iw, exceptionStream);
                        goto continueStartOver;
                    }
                }
                catch (Exception t)
                {
                    DummySystem.@out.Println("Unexpected exception: dumping fake-exception-log:...");
                    exceptionStream.Flush();
                    DummySystem.@out.Println(exceptionLog.ToString(Encoding.UTF8));
                    DummySystem.@out.Flush();
                    Rethrow.DoRethrow(t);
                }

                continueStartOver:;
            }

        dir.Dispose();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST PASSED: dumping fake-exception-log:...");
            DummySystem.@out.Println(exceptionLog.ToString(Encoding.UTF8));
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            // we are going to make it angry
            tokenizer.SetEnableChecks(false);
            TokenStream stream = tokenizer;
            // emit some payloads
            if (fieldName.Contains("payloads"))
            {
                stream = new MockVariableLengthPayloadFilter(new Random(analyzerSeed), stream);
            }

            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly int analyzerSeed;
        public AnonymousAnalyzer(int analyzerSeed)
        {
            this.analyzerSeed = analyzerSeed;
        }
    }

    private Exception GetTragedy(Exception disaster, Lucene.Index.IndexWriter writer, System.IO.StreamWriter log)
    {
        Exception e = disaster;
        if (e is ObjectDisposedException)
        {
            e = e.GetCause();
        }

        if (e is Exception && e.GetMessage() != null && e.GetMessage().Contains("Fake"))
        {
            log.Println("\nTEST: got expected fake exc:" + e.GetMessage());
            e.PrintStackTrace(log);
            // TODO: remove rollback here, and add this assert to ensure "full OOM protection" anywhere IW
            // does writes
            // assertTrue("hit OOM but writer is still open, WTF: ", writer.isClosed());
            try
            {
                writer.Rollback();
            }
            catch (Exception t)
            {
                t.PrintStackTrace(log);
            }

            return (Exception)(e);
        }
        else
        {
            Rethrow.DoRethrow(disaster);
            // dead
            return null;
        }
    }

    public virtual void TestOOM()
    {
        Random r = new Random(Random().NextInt());
        DoTest(new AnonymousFailure(r));
    }

    private sealed class AnonymousFailure : Failure
    {
        private Random r;

        public AnonymousFailure(Random r)
        {
            this.r = r;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Lucene.Index.IndexWriter)))
                {
                    throw new OutOfMemoryException("Fake OutOfMemoryError");
                }
            }
        }
    }

    public virtual void TestUnknownError()
    {
        Random r = new Random(Random().NextInt());
        DoTest(new AnonymousFailure1(r));
    }

    private sealed class AnonymousFailure1 : Failure
    {
        private Random r;

        public AnonymousFailure1(Random r)
        {
            this.r = r;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Lucene.Index.IndexWriter)))
                {
                    throw new UnknownError("Fake UnknownError");
                }
            }
        }
    }

    public virtual void TestLinkageError()
    {
        Random r = new Random(Random().NextInt());
        DoTest(new AnonymousFailure2(r));
    }

    private sealed class AnonymousFailure2 : Failure
    {
        private Random r;

        public AnonymousFailure2(Random r)
        {
            this.r = r;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Lucene.Index.IndexWriter)))
                {
                    throw new LinkageError("Fake LinkageError");
                }
            }
        }
    }

    public virtual void TestIOError()
    {
        Random r = new Random(Random().NextInt());
        DoTest(new AnonymousFailure3(r));
    }

    private sealed class AnonymousFailure3 : Failure
    {
        private Random r;

        public AnonymousFailure3(Random r)
        {
            this.r = r;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Lucene.Index.IndexWriter)))
                {
                    throw new IOException("Fake IOError", new Exception("Fake IOError"));
                }
            }
        }
    }

    [Nightly]
    public virtual void TestCheckpoint()
    {
        Random r = new Random(Random().NextInt());
        DoTest(new AnonymousFailure4(r));
    }

    private sealed class AnonymousFailure4 : Failure
    {
        private Random r;

        public AnonymousFailure4(Random r)
        {
            this.r = r;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(4) == 0)
            {
                if (CallStackContains(typeof(IndexFileDeleter), "Checkpoint"))
                {
                    throw new OutOfMemoryException("Fake OutOfMemoryError");
                }
            }
        }
    }
}