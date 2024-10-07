using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using static Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class TestIndexWriterOnError : LuceneTestCase
{
    // just one thread, serial merge policy, hopefully debuggable
    private void DoTest(MockDirectoryWrapper.Failure failOn)
    {
        // log all exceptions we hit, in case we fail (for debugging)
        System.IO.MemoryStream exceptionLog = new System.IO.MemoryStream();
        System.IO.Stream exceptionStream = new System.IO.Stream(exceptionLog, true, UTF_8);
        long analyzerSeed = Random().NextLong();
        Analyzer analyzer = new AnonymousAnalyzer(analyzerSeed);
        MockDirectoryWrapper dir = null;
        int numIterations = TEST_NIGHTLY ? AtLeast(100) : AtLeast(5);
        STARTOVER:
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
                    Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
                    // just for now, try to keep this test reproducible
                    conf.SetMergeScheduler(new SerialMergeScheduler());
                    // test never makes it this far...
                    int numDocs = AtLeast(2000);
                    Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
                    // ensure there is always a commit
                    iw.Commit();
                    dir.FailOn(failOn);
                    for (int i = 0; i < numDocs; i++)
                    {
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                                    iw.UpdateNumericDocValue(new Term("id", Convert.ToString(i)), "dv", i + 1);
                                }
                                else if (thingToDo == 2)
                                {
                                    iw.UpdateBinaryDocValue(new Term("id", Convert.ToString(i)), "dv2", new BytesRef(Convert.ToString(i + 1)));
                                }
                            }
                            catch (Exception disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                continue;
                            }
                            catch (ObjectDisposedException disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                continue;
                            }
                        }
                        else
                        {
                            // block docs
                            Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
                            doc2.Add(NewStringField("id", Convert.ToString(-i), Field.Store.NO));
                            doc2.Add(NewTextField("text1", TestUtil.RandomAnalysisString(Random(), 20, true), Field.Store.NO));
                            doc2.Add(new StoredField("stored1", "foo"));
                            doc2.Add(new StoredField("stored1", "bar"));
                            doc2.Add(NewField("text_vectors", TestUtil.RandomAnalysisString(Random(), 6, true), ft));
                            try
                            {
                                iw.AddDocuments(Arrays.AsList(doc, doc2));
                                // we made it, sometimes delete our docs
                                if (Random().NextBoolean())
                                {
                                    iw.DeleteDocuments(new Term("id", Convert.ToString(i)), new Term("id", Convert.ToString(-i)));
                                }
                            }
                            catch (Exception disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                continue;
                            }
                            catch (ObjectDisposedException disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                continue;
                            }
                        }

                        if (Random().NextInt(10) == 0)
                        {
                            // trigger flush:
                            try
                            {
                                if (Random().NextBoolean())
                                {
                                    Org.Apache.Lucene.Index.DirectoryReader ir = null;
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
                                continue;
                            }
                            catch (ObjectDisposedException disaster)
                            {
                                GetTragedy(disaster, iw, exceptionStream);
                                continue;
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
                        continue;
                    }
                    catch (ObjectDisposedException disaster)
                    {
                        GetTragedy(disaster, iw, exceptionStream);
                        continue;
                    }
                }
                catch (Exception t)
                {
                    System.@out.Println("Unexpected exception: dumping fake-exception-log:...");
                    exceptionStream.Flush();
                    System.@out.Println(exceptionLog.ToString(UTF_8));
                    System.@out.Flush();
                    Rethrow.Rethrow(t);
                }
            }

        dir.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("TEST PASSED: dumping fake-exception-log:...");
            System.@out.Println(exceptionLog.ToString(UTF_8));
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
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

        private readonly long analyzerSeed;
        public AnonymousAnalyzer(long analyzerSeed)
        {
            this.analyzerSeed = analyzerSeed;
        }
    }

    private Exception GetTragedy(Exception disaster, Org.Apache.Lucene.Index.IndexWriter writer, System.IO.Stream log)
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
            Rethrow.Rethrow(disaster);
            // dead
            return null;
        }
    }

    public virtual void TestOOM()
    {
        Random r = new Random(Random().NextLong());
        DoTest(new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure());
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Org.Apache.Lucene.Index.IndexWriter)))
                {
                    throw new OutOfMemoryException("Fake OutOfMemoryError");
                }
            }
        }
    }

    public virtual void TestUnknownError()
    {
        Random r = new Random(Random().NextLong());
        DoTest(new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure1());
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure1 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Org.Apache.Lucene.Index.IndexWriter)))
                {
                    throw new UnknownError("Fake UnknownError");
                }
            }
        }
    }

    public virtual void TestLinkageError()
    {
        Random r = new Random(Random().NextLong());
        DoTest(new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure2());
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure2 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Org.Apache.Lucene.Index.IndexWriter)))
                {
                    throw new LinkageError("Fake LinkageError");
                }
            }
        }
    }

    public virtual void TestIOError()
    {
        Random r = new Random(Random().NextLong());
        DoTest(new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure3());
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure3 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(3000) == 0)
            {
                if (CallStackContains(typeof(Org.Apache.Lucene.Index.IndexWriter)))
                {
                    throw new IOError(new Exception("Fake IOError"));
                }
            }
        }
    }

    public virtual void TestCheckpoint()
    {
        Random r = new Random(Random().NextLong());
        DoTest(new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure4());
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure4 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (r.NextInt(4) == 0)
            {
                if (CallStackContains(typeof(IndexFileDeleter), "checkpoint"))
                {
                    throw new OutOfMemoryException("Fake OutOfMemoryError");
                }
            }
        }
    }
}