using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
[SuppressCodecs("SimpleText")]
public class TestIndexWriterExceptions : LuceneTestCase
{
    private record DocCopyIterator(Org.Apache.Lucene.Document.Document doc, int count) : IEnumerable<Org.Apache.Lucene.Document.Document>
    {
        private static readonly FieldType custom1 = new FieldType(TextField.TYPE_NOT_STORED);
        private static readonly FieldType custom2 = new FieldType();
        private static readonly FieldType custom3 = new FieldType();
        private static readonly FieldType custom4 = new FieldType(StringField.TYPE_NOT_STORED);
        private static readonly FieldType custom5 = new FieldType(TextField.TYPE_STORED);
        static DocCopyIterator()
        {
            custom1.SetStoreTermVectors(true);
            custom1.SetStoreTermVectorPositions(true);
            custom1.SetStoreTermVectorOffsets(true);
            custom2.SetStored(true);
            custom2.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            custom3.SetStored(true);
            custom4.SetStoreTermVectors(true);
            custom4.SetStoreTermVectorPositions(true);
            custom4.SetStoreTermVectorOffsets(true);
            custom5.SetStoreTermVectors(true);
            custom5.SetStoreTermVectorPositions(true);
            custom5.SetStoreTermVectorOffsets(true);
        }

        public virtual IEnumerator<Org.Apache.Lucene.Document.Document> GetEnumerator()
        {
            return new AnonymousIEnumerator(this);
        }

        private sealed class AnonymousIEnumerator : IEnumerator<Org.Apache.Lucene.Document.Document>
        {
            internal int upto;
            public bool HasNext()
            {
                return upto < this.pclass.count;
            }

            public Org.Apache.Lucene.Document.Document Next()
            {
                upto++;
                return this.pclass.doc;
            }

            public void Remove()
            {
                throw new NotSupportedException();
            }

            Org.Apache.Lucene.Document.Document System.Collections.Generic.IEnumerator<Org.Apache.Lucene.Document.Document>.Current
            {
                get
                {
                    throw new NotImplementedException();
                }
            }

            public bool MoveNext()
            {
                throw new NotImplementedException();
            }

            public void Reset()
            {
                throw new NotImplementedException();
            }

            object System.Collections.IEnumerator.Current
            {
                get
                {
                    throw new NotImplementedException();
                }
            }

            public void Dispose()
            {
                throw new NotImplementedException();
            }

            private readonly TestIndexWriterExceptions pclass;
            public AnonymousIEnumerator(TestIndexWriterExceptions pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    private class IndexerThread : ThreadWrapper
    {
        internal Org.Apache.Lucene.Index.IndexWriter writer;
        internal readonly Random r = new Random(Random().NextLong());
        internal volatile Exception failure;
        public IndexerThread(int i, Org.Apache.Lucene.Index.IndexWriter writer)
        {
            SetName("Indexer " + i);
            this.writer = writer;
        }

        public virtual void Run()
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField(r, "content1", "aaa bbb ccc ddd", Field.Store.YES));
            doc.Add(NewField(r, "content6", "aaa bbb ccc ddd", DocCopyIterator.custom1));
            doc.Add(NewField(r, "content2", "aaa bbb ccc ddd", DocCopyIterator.custom2));
            doc.Add(NewField(r, "content3", "aaa bbb ccc ddd", DocCopyIterator.custom3));
            doc.Add(NewTextField(r, "content4", "aaa bbb ccc ddd", Field.Store.NO));
            doc.Add(NewStringField(r, "content5", "aaa bbb ccc ddd", Field.Store.NO));
            doc.Add(new NumericDocValuesField("numericdv", 5));
            doc.Add(new BinaryDocValuesField("binarydv", new BytesRef("hello")));
            doc.Add(new SortedDocValuesField("sorteddv", new BytesRef("world")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", new BytesRef("hellllo")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", new BytesRef("again")));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 10));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 5));
            doc.Add(NewField(r, "content7", "aaa bbb ccc ddd", DocCopyIterator.custom4));
            Org.Apache.Lucene.Document.Field idField = NewField(r, "id", "", DocCopyIterator.custom2);
            doc.Add(idField);
            int maxIterations = 250;
            int iterations = 0;
            do
            {
                if (VERBOSE)
                {
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: IndexerThread: cycle");
                }

                this.pclass.doFail.Set(this);
                string id = "" + r.NextInt(50);
                idField.SetStringValue(id);
                Term idTerm = new Term("id", id);
                try
                {
                    if (r.NextBoolean())
                    {
                        writer.UpdateDocuments(idTerm, new DocCopyIterator(doc, TestUtil.NextInt(r, 1, 20)));
                    }
                    else
                    {
                        writer.UpdateDocument(idTerm, doc);
                    }
                }
                catch (Exception re)
                {
                    if (VERBOSE)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": EXC: ");
                        re.PrintStackTrace(System.@out);
                    }

                    try
                    {
                        TestUtil.CheckIndex(writer.GetDirectory());
                    }
                    catch (System.IO.IOException ioe)
                    {
                        System.@out.Println(Thread.CurrentThread().GetName() + ": unexpected exception1");
                        ioe.PrintStackTrace(System.@out);
                        failure = ioe;
                        break;
                    }
                }
                catch (Exception t)
                {
                    System.@out.Println(Thread.CurrentThread().GetName() + ": unexpected exception2");
                    t.PrintStackTrace(System.@out);
                    failure = t;
                    break;
                }

                this.pclass.doFail.Set(null);
                // After a possible exception (above) I should be able
                // to add a new document without hitting an
                // exception:
                try
                {
                    writer.UpdateDocument(idTerm, doc);
                }
                catch (Exception t)
                {
                    System.@out.Println(Thread.CurrentThread().GetName() + ": unexpected exception3");
                    t.PrintStackTrace(System.@out);
                    failure = t;
                    break;
                }
            }
            while (++iterations < maxIterations);
        }

        private readonly TestIndexWriterExceptions pclass;
    }

    internal ThreadLocal<ThreadWrapper> doFail = new ThreadLocal();
    private class TestPoint1 : RandomIndexWriter.TestPoint
    {
        internal Random r = new Random(Random().NextLong());
        public virtual void Apply(string name)
        {
            if (this.pclass.doFail.Get() != null && !name.Equals("startDoFlush") && r.NextInt(40) == 17)
            {
                if (VERBOSE)
                {
                    System.@out.Println(Thread.CurrentThread().GetName() + ": NOW FAIL: " + name);
                    new Exception().PrintStackTrace(System.@out);
                }

                throw new Exception(Thread.CurrentThread().GetName() + ": intentionally failing at " + name);
            }
        }

        private readonly TestIndexWriterExceptions pclass;
    }

    public virtual void TestRandomExceptions()
    {
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: start testRandomExceptions");
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
        Org.Apache.Lucene.Index.IndexWriter writer = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetRAMBufferSizeMB(0.1).SetMergeScheduler(new ConcurrentMergeScheduler()), new TestPoint1());
        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
        // writer.setMaxBufferedDocs(10);
        if (VERBOSE)
        {
            System.@out.Println("TEST: initial commit");
        }

        writer.Commit();
        IndexerThread thread = new IndexerThread(0, writer);
        thread.Run();
        if (thread.failure != null)
        {
            thread.failure.PrintStackTrace(System.@out);
            Fail("thread " + thread.GetName() + ": hit unexpected failure");
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: commit after thread start");
        }

        writer.Commit();
        try
        {
            writer.Dispose();
        }
        catch (Exception t)
        {
            System.@out.Println("exception during close:");
            t.PrintStackTrace(System.@out);
            writer.Rollback();
        }

        // Confirm that when doc hits exception partway through tokenization, it's deleted:
        IndexReader r2 = DirectoryReader.Open(dir);
        int count = r2.DocFreq(new Term("content4", "aaa"));
        int count2 = r2.DocFreq(new Term("content4", "ddd"));
        AssertEquals(count, count2);
        r2.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomExceptionsThreads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
        Org.Apache.Lucene.Index.IndexWriter writer = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetRAMBufferSizeMB(0.2).SetMergeScheduler(new ConcurrentMergeScheduler()), new TestPoint1());
        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
        // writer.setMaxBufferedDocs(10);
        writer.Commit();
        int NUM_THREADS = 4;
        IndexerThread[] threads = new IndexerThread[NUM_THREADS];
        for (int i = 0; i < NUM_THREADS; i++)
        {
            threads[i] = new IndexerThread(i, writer);
            threads[i].Start();
        }

        for (int i = 0; i < NUM_THREADS; i++)
            threads[i].Join();
        for (int i = 0; i < NUM_THREADS; i++)
            if (threads[i].failure != null)
            {
                Fail("thread " + threads[i].GetName() + ": hit unexpected failure");
            }

        writer.Commit();
        try
        {
            writer.Dispose();
        }
        catch (Exception t)
        {
            System.@out.Println("exception during close:");
            t.PrintStackTrace(System.@out);
            writer.Rollback();
        }

        // Confirm that when doc hits exception partway through tokenization, it's deleted:
        IndexReader r2 = DirectoryReader.Open(dir);
        int count = r2.DocFreq(new Term("content4", "aaa"));
        int count2 = r2.DocFreq(new Term("content4", "ddd"));
        AssertEquals(count, count2);
        r2.Dispose();
        dir.Dispose();
    }

    // LUCENE-1198
    private sealed class TestPoint2 : RandomIndexWriter.TestPoint
    {
        internal bool doFail;
        public void Apply(string name)
        {
            if (doFail && name.Equals("DocumentsWriterPerThread addDocuments start"))
                throw new Exception("intentionally failing");
        }
    }

    private static string CRASH_FAIL_MESSAGE = "I'm experiencing problems";
    private class CrashingFilter : TokenFilter
    {
        internal string fieldName;
        internal int count;
        public CrashingFilter(string fieldName, TokenStream input) : base(input)
        {
            this.fieldName = fieldName;
        }

        public override bool IncrementToken()
        {
            if (this.fieldName.Equals("crash") && count++ >= 4)
                throw new System.IO.IOException(CRASH_FAIL_MESSAGE);
            return input.IncrementToken();
        }

        public override void Reset()
        {
            base.Reset();
            count = 0;
        }
    }

    public virtual void TestExceptionDocumentsWriterInit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        TestPoint2 testPoint = new TestPoint2();
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), testPoint);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a field", Field.Store.YES));
        w.AddDocument(doc);
        testPoint.doFail = true;
        ExpectThrows(typeof(Exception), (() =>
        {
            w.AddDocument(doc);
        }));
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1208
    public virtual void TestExceptionJustBeforeFlush()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        AtomicBoolean doCrash = new AtomicBoolean();
        Analyzer analyzer = new AnonymousAnalyzer(Analyzer.PER_FIELD_REUSE_STRATEGY, doCrash);
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2), new TestPoint1());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a field", Field.Store.YES));
        w.AddDocument(doc);
        Org.Apache.Lucene.Document.Document crashDoc = new Org.Apache.Lucene.Document.Document();
        crashDoc.Add(NewTextField("crash", "do it on token 4", Field.Store.YES));
        doCrash.Set(true);
        ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            w.AddDocument(crashDoc);
        }));
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            TokenStream stream = tokenizer;
            if (doCrash.Get())
            {
                stream = new CrashingFilter(fieldName, stream);
            }

            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy;
        private readonly AtomicBoolean doCrash;
        public AnonymousAnalyzer(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy, AtomicBoolean doCrash) : base(reuseStrategy)
        {
            this.doCrash = doCrash;
        }
    }

    private sealed class TestPoint3 : RandomIndexWriter.TestPoint
    {
        internal bool doFail;
        internal bool failed;
        public void Apply(string name)
        {
            if (doFail && name.Equals("startMergeInit"))
            {
                failed = true;
                throw new Exception("intentionally failing");
            }
        }
    }

    // LUCENE-1210
    public virtual void TestExceptionOnMergeInit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        cms.SetSuppressExceptions();
        conf.SetMergeScheduler(cms);
        ((LogMergePolicy)(conf.GetMergePolicy())).SetMergeFactor(2);
        ((LogMergePolicy)(conf.GetMergePolicy())).SetTargetSearchConcurrency(1);
        TestPoint3 testPoint = new TestPoint3();
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, conf, testPoint);
        testPoint.doFail = true;
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a field", Field.Store.YES));
        for (int i = 0; i < 10; i++)
        {
            try
            {
                w.AddDocument(doc);
            }
            catch (Exception re)
            {
                break;
            }
        }

        try
        {
            ((ConcurrentMergeScheduler)(w.GetConfig().GetMergeScheduler())).Sync();
        }
        catch (InvalidOperationException ise)
        {
        }

        AssertTrue(testPoint.failed);
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1072
    public virtual void TestExceptionFromTokenStream()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new AnonymousAnalyzer1());
        conf.SetMaxBufferedDocs(Math.Max(3, conf.GetMaxBufferedDocs()));
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document brokenDoc = new Org.Apache.Lucene.Document.Document();
        string contents = "aa bb cc dd ee ff gg hh ii jj kk";
        brokenDoc.Add(NewTextField("content", contents, Field.Store.NO));
        ExpectThrows(typeof(Exception), (() =>
        {
            writer.AddDocument(brokenDoc);
        }));
        // Make sure we can add another normal document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aa bb cc dd", Field.Store.NO));
        writer.AddDocument(doc);
        // Make sure we can add another normal document
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aa bb cc dd", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        Term t = new Term("content", "aa");
        AssertEquals(3, reader.DocFreq(t));
        // Make sure the doc that hit the exception was marked
        // as deleted:
        PostingsEnum tdocs = TestUtil.Docs(Random(), reader, t.Field(), new BytesRef(t.Text()), null, 0);
        Bits liveDocs = MultiBits.GetLiveDocs(reader);
        int count = 0;
        while (tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            if (liveDocs == null || liveDocs[tdocs.DocID()])
            {
                count++;
            }
        }

        AssertEquals(2, count);
        AssertEquals(reader.DocFreq(new Term("content", "gg")), 0);
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousTokenFilter : TokenFilter
    {
        private int count = 0;
        public override bool IncrementToken()
        {
            if (count++ == 5)
            {
                throw new System.IO.IOException();
            }

            return input.IncrementToken();
        }

        public override void Reset()
        {
            base.Reset();
            this.count = 0;
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional
            // cases.
            return new TokenStreamComponents(tokenizer, new AnonymousTokenFilter(tokenizer));
        }
    }

    private class FailOnlyOnFlush : MockDirectoryWrapper.Failure
    {
        internal bool doFail = false;
        internal int count;
        public override void SetDoFail()
        {
            this.doFail = true;
        }

        public override void ClearDoFail()
        {
            this.doFail = false;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail)
            {
                if (CallStackContainsAnyOf("flush") && false == CallStackContainsAnyOf("finishDocument") && count++ >= 30)
                {
                    doFail = false;
                    throw new System.IO.IOException("now failing during flush");
                }
            }
        }
    }

    // make sure an aborting exception closes the writer:
    public virtual void TestDocumentsWriterAbort()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        FailOnlyOnFlush failure = new FailOnlyOnFlush();
        failure.SetDoFail();
        dir.FailOn(failure);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        string contents = "aa bb cc dd ee ff gg hh ii jj kk";
        doc.Add(NewTextField("content", contents, Field.Store.NO));
        bool hitError = false;
        writer.AddDocument(doc);
        ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            writer.AddDocument(doc);
        }));
        // only one flush should fail:
        AssertFalse(hitError);
        hitError = true;
        AssertTrue(writer.IsDeleterClosed());
        AssertTrue(writer.IsClosed());
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    public virtual void TestDocumentsWriterExceptions()
    {
        Analyzer analyzer = new AnonymousAnalyzer2(Analyzer.PER_FIELD_REUSE_STRATEGY);
        for (int i = 0; i < 2; i++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: cycle i=" + i);
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMergePolicy(NewLogMergePolicy()));
            // don't allow a sudden merge to clean up the deleted
            // doc below:
            LogMergePolicy lmp = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
            lmp.SetMergeFactor(Math.Max(lmp.GetMergeFactor(), 5));
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            writer.AddDocument(doc);
            writer.AddDocument(doc);
            doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
            doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
            try
            {
                writer.AddDocument(doc);
                Fail("did not hit expected exception");
            }
            catch (System.IO.IOException ioe)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: hit expected exception");
                    ioe.PrintStackTrace(System.@out);
                }
            }

            if (0 == i)
            {
                doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                writer.AddDocument(doc);
                writer.AddDocument(doc);
            }

            writer.Dispose();
            if (VERBOSE)
            {
                System.@out.Println("TEST: open reader");
            }

            IndexReader reader = DirectoryReader.Open(dir);
            if (i == 0)
            {
                int expected = 5;
                AssertEquals(expected, reader.DocFreq(new Term("contents", "here")));
                AssertEquals(expected, reader.MaxDoc());
                int numDel = 0;
                Bits liveDocs = MultiBits.GetLiveDocs(reader);
                AssertNotNull(liveDocs);
                StoredFields storedFields = reader.StoredFields();
                TermVectors termVectors = reader.TermVectors();
                for (int j = 0; j < reader.MaxDoc(); j++)
                {
                    if (!liveDocs[j])
                        numDel++;
                    else
                    {
                        storedFields.Document(j);
                        termVectors[j];
                    }
                }

                AssertEquals(1, numDel);
            }

            reader.Dispose();
            writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10));
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            for (int j = 0; j < 17; j++)
                writer.AddDocument(doc);
            writer.ForceMerge(1);
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
            int expected = 19 + (1 - i) * 2;
            AssertEquals(expected, reader.DocFreq(new Term("contents", "here")));
            AssertEquals(expected, reader.MaxDoc());
            int numDel = 0;
            AssertNull(MultiBits.GetLiveDocs(reader));
            StoredFields storedFields = reader.StoredFields();
            TermVectors termVectors = reader.TermVectors();
            for (int j = 0; j < reader.MaxDoc(); j++)
            {
                storedFields.Document(j);
                termVectors[j];
            }

            reader.Dispose();
            AssertEquals(0, numDel);
            dir.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            return new TokenStreamComponents(tokenizer, new CrashingFilter(fieldName, tokenizer));
        }
    }

    public virtual void TestDocumentsWriterExceptionFailOneDoc()
    {
        Analyzer analyzer = new AnonymousAnalyzer3(Analyzer.PER_FIELD_REUSE_STRATEGY);
        for (int i = 0; i < 10; i++)
        {
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(-1).SetRAMBufferSizeMB(Random().NextBoolean() ? 0.00001 : int.MaxValue).SetMergePolicy(new AnonymousFilterMergePolicy(NoMergePolicy.INSTANCE))))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                writer.AddDocument(doc);
                doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
                doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
                ExpectThrows(typeof(System.IO.IOException), (() =>
                {
                    writer.AddDocument(doc);
                }));
                writer.Commit();
                using (IndexReader reader = DirectoryReader.Open(dir))
                {
                    AssertEquals(2, reader.DocFreq(new Term("contents", "here")));
                    AssertEquals(2, reader.MaxDoc());
                    AssertEquals(1, reader.NumDocs());
                }
            }
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            return new TokenStreamComponents(tokenizer, new CrashingFilter(fieldName, tokenizer));
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return true;
        }
    }

    public virtual void TestDocumentsWriterExceptionThreads()
    {
        Analyzer analyzer = new AnonymousAnalyzer4(Analyzer.PER_FIELD_REUSE_STRATEGY);
        int NUM_THREAD = 3;
        int NUM_ITER = AtLeast(10);
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            {
                Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(int.MaxValue).SetRAMBufferSizeMB(-1).SetMergePolicy(new AnonymousFilterMergePolicy1(NoMergePolicy.INSTANCE)));
                int finalI = i;
                ThreadWrapper[] threads = new ThreadWrapper[NUM_THREAD];
                for (int t = 0; t < NUM_THREAD; t++)
                {
                    threads[t] = new AnonymousThreadWrapper(NUM_ITER, writer, finalI);
                    threads[t].Start();
                }

                for (int t = 0; t < NUM_THREAD; t++)
                    threads[t].Join();
                writer.Dispose();
            }

            IndexReader reader = DirectoryReader.Open(dir);
            int expected = (3 + (1 - i) * 2) * NUM_THREAD * NUM_ITER;
            AssertEquals("i=" + i, expected, reader.DocFreq(new Term("contents", "here")));
            AssertEquals(expected, reader.MaxDoc());
            int numDel = 0;
            Bits liveDocs = MultiBits.GetLiveDocs(reader);
            AssertNotNull(liveDocs);
            StoredFields storedFields = reader.StoredFields();
            TermVectors termVectors = reader.TermVectors();
            for (int j = 0; j < reader.MaxDoc(); j++)
            {
                if (!liveDocs[j])
                    numDel++;
                else
                {
                    storedFields.Document(j);
                    termVectors[j];
                }
            }

            reader.Dispose();
            AssertEquals(NUM_THREAD * NUM_ITER, numDel);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10));
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            for (int j = 0; j < 17; j++)
                writer.AddDocument(doc);
            writer.ForceMerge(1);
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
            expected += 17 - NUM_THREAD * NUM_ITER;
            AssertEquals(expected, reader.DocFreq(new Term("contents", "here")));
            AssertEquals(expected, reader.MaxDoc());
            AssertNull(MultiBits.GetLiveDocs(reader));
            storedFields = reader.StoredFields();
            termVectors = reader.TermVectors();
            for (int j = 0; j < reader.MaxDoc(); j++)
            {
                storedFields.Document(j);
                termVectors[j];
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            return new TokenStreamComponents(tokenizer, new CrashingFilter(fieldName, tokenizer));
        }
    }

    private sealed class AnonymousFilterMergePolicy1 : FilterMergePolicy
    {
        // don't use a merge policy here they depend on the DWPThreadPool and its
        // max thread states etc.
        // we also need to keep fully deleted segments since otherwise we clean up
        // fully deleted ones and if we
        // flush the one that has only the failed document the docFreq checks will
        // be off below.
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            return true;
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                for (int iter = 0; iter < NUM_ITER; iter++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                    writer.AddDocument(doc);
                    writer.AddDocument(doc);
                    doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
                    doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
                    ExpectThrows(typeof(System.IO.IOException), (() =>
                    {
                        writer.AddDocument(doc);
                    }));
                    if (0 == finalI)
                    {
                        Org.Apache.Lucene.Document.Document extraDoc = new Org.Apache.Lucene.Document.Document();
                        extraDoc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                        writer.AddDocument(extraDoc);
                        writer.AddDocument(extraDoc);
                    }
                }
            }
            catch (Exception t)
            {
                lock (this)
                {
                    System.@out.Println(Thread.CurrentThread().GetName() + ": ERROR: hit unexpected exception");
                    t.PrintStackTrace(System.@out);
                }

                Fail();
            }
        }

        private readonly int NUM_ITER;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        private readonly int finalI;
        public AnonymousThreadWrapper(int NUM_ITER, Org.Apache.Lucene.Index.IndexWriter writer, int finalI)
        {
            this.NUM_ITER = NUM_ITER;
            this.writer = writer;
            this.finalI = finalI;
        }
    }

    // Throws IOException during MockDirectoryWrapper.sync
    private class FailOnlyInSync : MockDirectoryWrapper.Failure
    {
        internal bool didFail;
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail)
            {
                if (CallStackContains(typeof(MockDirectoryWrapper), "sync"))
                {
                    didFail = true;
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: now throw exc:");
                        new Exception().PrintStackTrace(System.@out);
                    }

                    throw new System.IO.IOException("now failing on purpose during sync");
                }
            }
        }
    }

    // TODO: these are also in TestIndexWriter... add a simple doc-writing method
    // like this to LuceneTestCase?
    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    // LUCENE-1044: test exception during sync
    public virtual void TestExceptionDuringSync()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        FailOnlyInSync failure = new FailOnlyInSync();
        dir.FailOn(failure);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(5)));
        failure.SetDoFail();
        for (int i = 0; i < 23; i++)
        {
            AddDoc(writer);
            if ((i - 1) % 2 == 0)
            {
                try
                {
                    writer.Commit();
                }
                catch (System.IO.IOException ioe)
                {
                }
            }
        }

        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).Sync();
        AssertTrue(failure.didFail);
        failure.ClearDoFail();
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs());
        reader.Dispose();
        dir.Dispose();
    }

    private class FailOnlyInCommit : MockDirectoryWrapper.Failure
    {
        internal bool failOnCommit, failOnDeleteFile, failOnSyncMetadata;
        private readonly bool dontFailDuringGlobalFieldMap;
        private readonly bool dontFailDuringSyncMetadata;
        private static readonly string PREPARE_STAGE = "prepareCommit";
        private static readonly string FINISH_STAGE = "finishCommit";
        private readonly string stage;
        public FailOnlyInCommit(bool dontFailDuringGlobalFieldMap, bool dontFailDuringSyncMetadata, string stage)
        {
            this.dontFailDuringGlobalFieldMap = dontFailDuringGlobalFieldMap;
            this.dontFailDuringSyncMetadata = dontFailDuringSyncMetadata;
            this.stage = stage;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            bool isCommit = CallStackContains(typeof(SegmentInfos), stage);
            bool isDelete = CallStackContains(typeof(MockDirectoryWrapper), "deleteFile");
            bool isSyncMetadata = CallStackContains(typeof(MockDirectoryWrapper), "syncMetaData");
            bool isInGlobalFieldMap = CallStackContains(typeof(SegmentInfos), "writeGlobalFieldMap");
            if (isInGlobalFieldMap && dontFailDuringGlobalFieldMap)
            {
                isCommit = false;
            }

            if (isSyncMetadata && dontFailDuringSyncMetadata)
            {
                isCommit = false;
            }

            if (isCommit)
            {
                if (!isDelete)
                {
                    failOnCommit = true;
                    failOnSyncMetadata = isSyncMetadata;
                    throw new Exception("now fail first");
                }
                else
                {
                    failOnDeleteFile = true;
                    throw new System.IO.IOException("now fail during delete");
                }
            }
        }
    }

    public virtual void TestExceptionsDuringCommit()
    {
        FailOnlyInCommit[] failures = new FailOnlyInCommit[]
        {
            new FailOnlyInCommit(false, true, FailOnlyInCommit.PREPARE_STAGE),
            new FailOnlyInCommit(true, false, FailOnlyInCommit.PREPARE_STAGE),
            new FailOnlyInCommit(true, true, FailOnlyInCommit.PREPARE_STAGE),
            new FailOnlyInCommit(false, true, FailOnlyInCommit.FINISH_STAGE)
        };
        foreach (FailOnlyInCommit failure in failures)
        {
            MockDirectoryWrapper dir = NewMockDirectory();
            dir.SetFailOnCreateOutput(false);
            int fileCount = dir.ListAll().Length;
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("field", "a field", Field.Store.YES));
            w.AddDocument(doc);
            dir.FailOn(failure);
            ExpectThrows(typeof(Exception), (() =>
            {
                w.Dispose();
            }));
            AssertTrue("failOnCommit=" + failure.failOnCommit + " failOnDeleteFile=" + failure.failOnDeleteFile + " failOnSyncMetadata=" + failure.failOnSyncMetadata + "", failure.failOnCommit && (failure.failOnDeleteFile || failure.failOnSyncMetadata));
            w.Rollback();
            string[] files = dir.ListAll();
            AssertTrue(files.Length == fileCount || (files.Length == fileCount + 1 && DummyArrays.AsList(files).Contains(IndexWriter.WRITE_LOCK_NAME)));
            dir.Dispose();
        }
    }

    public virtual void TestForceMergeExceptions()
    {
        Org.Apache.Lucene.Store.Directory startDir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        ((LogMergePolicy)(conf.GetMergePolicy())).SetMergeFactor(100);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(startDir, conf);
        for (int i = 0; i < 27; i++)
        {
            AddDoc(w);
        }

        w.Dispose();
        int iter = TEST_NIGHTLY ? 200 : 10;
        for (int i = 0; i < iter; i++)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter " + i);
            }

            MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(startDir));
            conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler());
            ((ConcurrentMergeScheduler)(conf.GetMergeScheduler())).SetSuppressExceptions();
            w = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
            dir.SetRandomIOExceptionRate(0.5);
            try
            {
                w.ForceMerge(1);
            }
            catch (InvalidOperationException ise)
            {
            }
            catch (System.IO.IOException ioe)
            {
                if (ioe.GetCause() == null)
                {
                    Fail("forceMerge threw IOException without root cause");
                }
            }

            dir.SetRandomIOExceptionRate(0);
            // System.out.println("TEST: now close IW");
            try
            {
                w.Dispose();
            }
            catch (InvalidOperationException ise)
            {
            }

            dir.Dispose();
        }

        startDir.Dispose();
    }

    // LUCENE-1429
    public virtual void TestOutOfMemoryErrorCausesCloseToFail()
    {
        AtomicBoolean thrown = new AtomicBoolean(false);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetInfoStream(new AnonymousInfoStream()));
        ExpectThrows(typeof(OutOfMemoryException), (() =>
        {
            writer.Dispose();
        }));
        // throws IllegalStateEx w/o bug fix
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (message.StartsWith("now flush at close") && thrown.CompareAndSet(false, true))
            {
                throw new OutOfMemoryException("fake OOME at " + message);
            }
        }

        public override bool IsEnabled(string component)
        {
            return true;
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// If IW hits OOME during indexing, it should refuse to commit any further changes.
    /// </summary>
    public virtual void TestOutOfMemoryErrorRollback()
    {
        AtomicBoolean thrown = new AtomicBoolean(false);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetInfoStream(new AnonymousInfoStream1()));
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        ExpectThrows(typeof(OutOfMemoryException), (() =>
        {
            writer.Commit();
        }));
        try
        {
            writer.Dispose();
        }
        catch (ArgumentException ok)
        {
        }

        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        }));
        // IW should have done rollback() during close, since it hit OOME, and so no index should exist:
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream1 : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (message.Contains("startFullFlush") && thrown.CompareAndSet(false, true))
            {
                throw new OutOfMemoryException("fake OOME at " + message);
            }
        }

        public override bool IsEnabled(string component)
        {
            return true;
        }

        public override void Dispose()
        {
        }
    }

    // LUCENE-1347
    private sealed class TestPoint4 : RandomIndexWriter.TestPoint
    {
        internal bool doFail;
        public void Apply(string name)
        {
            if (doFail && name.Equals("rollback before checkpoint"))
                throw new Exception("intentionally failing");
        }
    }

    // LUCENE-1347
    public virtual void TestRollbackExceptionHang()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        TestPoint4 testPoint = new TestPoint4();
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), testPoint);
        AddDoc(w);
        testPoint.doFail = true;
        ExpectThrows(typeof(Exception), (() =>
        {
            w.Rollback();
        }));
        testPoint.doFail = false;
        w.Rollback();
        dir.Dispose();
    }

    // LUCENE-1044: Simulate checksum error in segments_N
    public virtual void TestSegmentsChecksumError()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        // we corrupt the index
        dir.SetCheckIndexOnClose(false);
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 100 documents
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
        }

        // close
        writer.Dispose();
        long gen = SegmentInfos.GetLastCommitGeneration(dir);
        AssertTrue("segment generation should be > 0 but got " + gen, gen > 0);
        string segmentsFileName = SegmentInfos.GetLastCommitSegmentsFileName(dir);
        IndexInput @in = dir.OpenInput(segmentsFileName, IOContext.READONCE);
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", 1 + gen), NewIOContext(Random()));
        @out.CopyBytes(@in, @in.Length() - 1);
        byte b = @in.ReadByte();
        @out.WriteByte((byte)((1 + b)));
        @out.Dispose();
        @in.Dispose();
        ExpectThrows(typeof(Org.Apache.Lucene.Index.CorruptIndexException), (() =>
        {
            DirectoryReader.Open(dir);
        }));
        dir.Dispose();
    }

    // Simulate a corrupt index by removing last byte of
    // latest segments file and make sure we get an
    // IOException trying to open the index:
    public virtual void TestSimulatedCorruptIndex1()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        // we are corrupting it!
        dir.SetCheckIndexOnClose(false);
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 100 documents
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
        }

        // close
        writer.Dispose();
        long gen = SegmentInfos.GetLastCommitGeneration(dir);
        AssertTrue("segment generation should be > 0 but got " + gen, gen > 0);
        string fileNameIn = SegmentInfos.GetLastCommitSegmentsFileName(dir);
        string fileNameOut = IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", 1 + gen);
        IndexInput @in = dir.OpenInput(fileNameIn, IOContext.READONCE);
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileNameOut, NewIOContext(Random()));
        long length = @in.Length();
        for (int i = 0; i < length - 1; i++)
        {
            @out.WriteByte(@in.ReadByte());
        }

        @in.Dispose();
        @out.Dispose();
        dir.DeleteFile(fileNameIn);
        ExpectThrows(typeof(Exception), (() =>
        {
            DirectoryReader.Open(dir);
        }));
        dir.Dispose();
    }

    // Simulate a corrupt index by removing one of the
    // files and make sure we get an IOException trying to
    // open the index:
    public virtual void TestSimulatedCorruptIndex2()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        // we are corrupting it!
        dir.SetCheckIndexOnClose(false);
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(true)).SetUseCompoundFile(true));
        MergePolicy lmp = writer.GetConfig().GetMergePolicy();
        // Force creation of CFS:
        lmp.SetNoCFSRatio(1.0);
        lmp.SetMaxCFSSegmentSizeMB(Double.POSITIVE_INFINITY);
        // add 100 documents
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
        }

        // close
        writer.Dispose();
        long gen = SegmentInfos.GetLastCommitGeneration(dir);
        AssertTrue("segment generation should be > 0 but got " + gen, gen > 0);
        bool corrupted = false;
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        foreach (SegmentCommitInfo si in sis)
        {
            AssertTrue(si.info.GetUseCompoundFile());
            IList<string> victims = new List<string>(si.info.Files());
            Collections.Shuffle(victims, Random());
            dir.DeleteFile(victims[0]);
            corrupted = true;
            break;
        }

        AssertTrue("failed to find cfs file to remove: ", corrupted);
        ExpectThrows(typeof(Exception), (() =>
        {
            DirectoryReader.Open(dir);
        }));
        dir.Dispose();
    }

    public virtual void TestTermVectorExceptions()
    {
        FailOnTermVectors[] failures = new FailOnTermVectors[]
        {
            new FailOnTermVectors(FailOnTermVectors.AFTER_INIT_STAGE),
            new FailOnTermVectors(FailOnTermVectors.INIT_STAGE)
        };
        int num = AtLeast(1);
        iters:
            for (int j = 0; j < num; j++)
            {
                foreach (FailOnTermVectors failure in failures)
                {
                    MockDirectoryWrapper dir = NewMockDirectory();
                    Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
                    dir.FailOn(failure);
                    int numDocs = 10 + Random().NextInt(30);
                    for (int i = 0; i < numDocs; i++)
                    {
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        // random TV
                        Org.Apache.Lucene.Document.Field field = NewTextField(Random(), "field", "a field", Field.Store.YES);
                        doc.Add(field);
                        try
                        {
                            w.AddDocument(doc);
                            AssertFalse(field.FieldType().StoreTermVectors());
                        }
                        catch (Exception e)
                        {
                            AssertTrue(e.GetMessage().StartsWith(FailOnTermVectors.EXC_MSG));
                            // This is an aborting exception, so writer is closed:
                            AssertTrue(w.IsDeleterClosed());
                            AssertTrue(w.IsClosed());
                            dir.Dispose();
                            continue;
                        }

                        if (Random().NextInt(20) == 0)
                        {
                            w.Commit();
                            TestUtil.CheckIndex(dir);
                        }
                    }

                    Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
                    document.Add(new TextField("field", "a field", Field.Store.YES));
                    w.AddDocument(document);
                    for (int i = 0; i < numDocs; i++)
                    {
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        Org.Apache.Lucene.Document.Field field = NewTextField(Random(), "field", "a field", Field.Store.YES);
                        doc.Add(field);
                        // random TV
                        try
                        {
                            w.AddDocument(doc);
                            AssertFalse(field.FieldType().StoreTermVectors());
                        }
                        catch (Exception e)
                        {
                            AssertTrue(e.GetMessage().StartsWith(FailOnTermVectors.EXC_MSG));
                        }

                        if (Random().NextInt(20) == 0)
                        {
                            w.Commit();
                            TestUtil.CheckIndex(dir);
                        }
                    }

                    document = new Org.Apache.Lucene.Document.Document();
                    document.Add(new TextField("field", "a field", Field.Store.YES));
                    w.AddDocument(document);
                    w.Dispose();
                    IndexReader reader = DirectoryReader.Open(dir);
                    AssertTrue(reader.NumDocs() > 0);
                    SegmentInfos.ReadLatestCommit(dir);
                    foreach (LeafReaderContext context in reader.Leaves())
                    {
                        AssertFalse(context.Reader().GetFieldInfos().HasTermVectors());
                    }

                    reader.Dispose();
                    dir.Dispose();
                }
            }
    }

    private class FailOnTermVectors : MockDirectoryWrapper.Failure
    {
        private static readonly string INIT_STAGE = "initTermVectorsWriter";
        private static readonly string AFTER_INIT_STAGE = "finishDocument";
        private static readonly string EXC_MSG = "FOTV";
        private readonly string stage;
        public FailOnTermVectors(string stage)
        {
            this.stage = stage;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(TermVectorsConsumer), stage))
            {
                throw new Exception(EXC_MSG);
            }
        }
    }

    public virtual void TestAddDocsNonAbortingException()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs1 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs1; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        IList<Org.Apache.Lucene.Document.Document> docs = new List();
        for (int docCount = 0; docCount < 7; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            docs.Add(doc);
            doc.Add(NewStringField("id", docCount + "", Field.Store.NO));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.NO));
            if (docCount == 4)
            {
                MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
                tokenizer.SetReader(new System.IO.StringReader("crash me on the 4th token"));
                tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
                Org.Apache.Lucene.Document.Field f = new Org.Apache.Lucene.Document.Field("crash", new CrashingFilter("crash", tokenizer), TextField.TYPE_NOT_STORED);
                doc.Add(f);
            }
        }

        System.IO.IOException expected = ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            w.AddDocuments(docs);
        }));
        AssertEquals(CRASH_FAIL_MESSAGE, expected.GetMessage());
        int numDocs2 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs2; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        PhraseQuery pq = new PhraseQuery("content", "silly", "good");
        AssertEquals(0, s.Count(pq));
        pq = new PhraseQuery("content", "good", "content");
        AssertEquals(numDocs1 + numDocs2, s.Count(pq));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestUpdateDocsNonAbortingException()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs1 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs1; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        // Use addDocs (no exception) to get docs in the index:
        IList<Org.Apache.Lucene.Document.Document> docs = new List();
        int numDocs2 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs2; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            docs.Add(doc);
            doc.Add(NewStringField("subid", "subs", Field.Store.NO));
            doc.Add(NewStringField("id", docCount + "", Field.Store.NO));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.NO));
        }

        w.AddDocuments(docs);
        int numDocs3 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs3; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        docs.Clear();
        int limit = TestUtil.NextInt(Random(), 2, 25);
        int crashAt = Random().NextInt(limit);
        for (int docCount = 0; docCount < limit; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            docs.Add(doc);
            doc.Add(NewStringField("id", docCount + "", Field.Store.NO));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.NO));
            if (docCount == crashAt)
            {
                MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
                tokenizer.SetReader(new System.IO.StringReader("crash me on the 4th token"));
                tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
                Org.Apache.Lucene.Document.Field f = new Org.Apache.Lucene.Document.Field("crash", new CrashingFilter("crash", tokenizer), TextField.TYPE_NOT_STORED);
                doc.Add(f);
            }
        }

        System.IO.IOException expected = ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            w.UpdateDocuments(new Term("subid", "subs"), docs);
        }));
        AssertEquals(CRASH_FAIL_MESSAGE, expected.GetMessage());
        int numDocs4 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs4; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        PhraseQuery pq = new PhraseQuery("content", "silly", "content");
        AssertEquals(numDocs2, s.Count(pq));
        pq = new PhraseQuery("content", "good", "content");
        AssertEquals(numDocs1 + numDocs3 + numDocs4, s.Count(pq));
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null string value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            // set to null value
            string value = null;
            doc.Add(new StoredField("foo", value));
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null string value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredFieldReuse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field theField = new StoredField("foo", "hello", StoredField.TYPE);
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            // set to null value
            theField.SetStringValue(null);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null byte[] value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(NullReferenceException), (() =>
        {
            // set to null value
            byte[] v = null;
            Org.Apache.Lucene.Document.Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null byte[] value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesFieldReuse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field theField = new StoredField("foo", new BytesRef("hello").bytes);
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows(typeof(NullReferenceException), (() =>
        {
            // set to null value
            byte[] v = null;
            theField.SetBytesValue(v);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null bytesref value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesRefField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            // set to null value
            BytesRef v = null;
            Org.Apache.Lucene.Document.Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
            Fail("didn't get expected exception");
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null bytesref value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesRefFieldReuse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field theField = new StoredField("foo", new BytesRef("hello"));
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            // set to null value
            BytesRef v = null;
            theField.SetBytesValue(v);
            iw.AddDocument(doc);
            Fail("didn't get expected exception");
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrazyPositionIncrementGap()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer5();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            doc.Add(NewTextField("foo", "bar", Field.Store.NO));
            doc.Add(NewTextField("foo", "bar", Field.Store.NO));
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.KEYWORD, false));
        }

        public override int GetPositionIncrementGap(string fieldName)
        {
            return -2;
        }
    }

    internal class UOEDirectory : FilterDirectory
    {
        internal bool doFail = false;
        /// <summary>
        /// </summary>
        protected UOEDirectory() : base(new ByteBuffersDirectory())
        {
        }

        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            if (doFail && name.StartsWith("segments_"))
            {
                if (CallStackContainsAnyOf("readCommit", "readLatestCommit"))
                {
                    throw new NotSupportedException("expected UOE");
                }
            }

            return base.OpenInput(name, context);
        }
    }

    public virtual void TestExceptionOnCtor()
    {
        UOEDirectory uoe = new UOEDirectory();
        Org.Apache.Lucene.Store.Directory d = new MockDirectoryWrapper(Random(), uoe);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(null));
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Dispose();
        uoe.doFail = true;
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(null));
        }));
        uoe.doFail = false;
        d.Dispose();
    }

    // See LUCENE-4870 TooManyOpenFiles errors are thrown as
    // FNFExceptions which can trigger data loss.
    public virtual void TestTooManyFileException()
    {
        // Create failure that throws Too many open files exception randomly
        MockDirectoryWrapper.Failure failure = new AnonymousFailure();
        MockDirectoryWrapper dir = NewMockDirectory();
        // The exception is only thrown on open input
        dir.SetFailOnOpenInput(true);
        dir.FailOn(failure);
        // Create an index with one document
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        // add a document
        iw.AddDocument(doc);
        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iw.Dispose();
        // Open and close the index a few times
        for (int i = 0; i < 10; i++)
        {
            failure.SetDoFail();
            iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            try
            {
                iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            }
            catch (InvalidOperationException ex)
            {
                // This is fine: we tripped IW's assert that all files it's about to fsync do exist:
                AssertTrue(ex.GetMessage().Matches("file .* does not exist; files=\\[.*\\]"));
            }
            catch (Org.Apache.Lucene.Index.CorruptIndexException ex)
            {
                // Exceptions are fine - we are running out of file handlers here
                continue;
            }
            catch (FileNotFoundException ex)
            {
                continue;
            }
            catch (System.IO.FileNotFoundException ex)
            {
                continue;
            }

            failure.ClearDoFail();
            iw.Dispose();
            ir = DirectoryReader.Open(dir);
            AssertEquals("lost document after iteration: " + i, 1, ir.NumDocs());
            ir.Dispose();
        }

        // Check if document is still there
        failure.ClearDoFail();
        ir = DirectoryReader.Open(dir);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        public override MockDirectoryWrapper.Failure Reset()
        {
            doFail = false;
            return this;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail)
            {
                if (Random().NextBoolean())
                {
                    throw new FileNotFoundException("some/file/name.ext (Too many open files)");
                }
            }
        }
    }

    // kind of slow, but omits positions, so just CPU
    public virtual void TestTooManyTokens()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", new AnonymousTokenStream(), ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            iw.AddDocument(doc);
        }));
        AssertTrue(expected.GetMessage().Contains("too many tokens"));
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        internal CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        internal PositionIncrementAttribute posIncAtt = AddAttribute(typeof(PositionIncrementAttribute));
        internal long num = 0;
        public override bool IncrementToken()
        {
            if (num == int.MaxValue + 1)
            {
                return false;
            }

            ClearAttributes();
            if (num == 0)
            {
                posIncAtt.SetPositionIncrement(1);
            }
            else
            {
                posIncAtt.SetPositionIncrement(0);
            }

            termAtt.Append("a");
            num++;
            if (VERBOSE && num % 1000000 == 0)
            {
                System.@out.Println("indexed: " + num);
            }

            return true;
        }
    }

    public virtual void TestExceptionDuringRollback()
    {
        // currently: fail in two different places
        string messageToFailOn = Random().NextBoolean() ? "rollback: done finish merges" : "rollback before checkpoint";
        // infostream that throws exception during rollback
        InfoStream evilInfoStream = new AnonymousInfoStream2(messageToFailOn);
        // we want to ensure we don't leak any locks or file handles
        Org.Apache.Lucene.Store.Directory dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        iwc.SetInfoStream(evilInfoStream);
        // TODO: cutover to RandomIndexWriter.mockIndexWriter?
        Org.Apache.Lucene.Index.IndexWriter iw = new AnonymousOrgApacheLuceneIndexIndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        for (int i = 0; i < 10; i++)
        {
            iw.AddDocument(doc);
        }

        iw.Commit();
        iw.AddDocument(doc);
        // pool readers
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(iw);
        // sometimes sneak in a pending commit: we don't want to leak a file handle to that segments_N
        if (Random().NextBoolean())
        {
            iw.PrepareCommit();
        }

        Exception expected = ExpectThrows(typeof(Exception), (() =>
        {
            iw.Rollback();
        }));
        AssertEquals("BOOM!", expected.GetMessage());
        r.Dispose();
        // even though we hit exception: we are closed, no locks or files held, index in good state
        AssertTrue(iw.IsClosed());
        dir.ObtainLock(IndexWriter.WRITE_LOCK_NAME).Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals(10, r.MaxDoc());
        r.Dispose();
        // no leaks
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream2 : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (messageToFailOn.Equals(message))
            {
                throw new Exception("BOOM!");
            }
        }

        public override bool IsEnabled(string component)
        {
            return true;
        }

        public override void Dispose()
        {
        }

        private readonly // currently: fail in two different places
        string messageToFailOn;
        public AnonymousInfoStream2(// currently: fail in two different places
        string messageToFailOn)
        {
            this.messageToFailOn = messageToFailOn;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }

    public virtual void TestRandomExceptionDuringRollback()
    {
        // fail in random places on i/o
        int numIters = RANDOM_MULTIPLIER * 75;
        for (int iter = 0; iter < numIters; iter++)
        {
            MockDirectoryWrapper dir = NewMockDirectory();
            dir.FailOn(new AnonymousFailure1());
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int i = 0; i < 10; i++)
            {
                iw.AddDocument(doc);
            }

            iw.Commit();
            iw.AddDocument(doc);
            // pool readers
            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(iw);
            // sometimes sneak in a pending commit: we don't want to leak a file handle to that segments_N
            if (Random().NextBoolean())
            {
                iw.PrepareCommit();
            }

            try
            {
                iw.Rollback();
            }
            catch (FakeIOException expected)
            {
            }

            r.Dispose();
            // even though we hit exception: we are closed, no locks or files held, index in good state
            AssertTrue(iw.IsClosed());
            dir.ObtainLock(IndexWriter.WRITE_LOCK_NAME).Dispose();
            r = DirectoryReader.Open(dir);
            AssertEquals(10, r.MaxDoc());
            r.Dispose();
            // no leaks
            dir.Dispose();
        }
    }

    private sealed class AnonymousFailure1 : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (Random().NextInt(10) != 0)
            {
                return;
            }

            if (CallStackContainsAnyOf("rollbackInternal"))
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: now fail; thread=" + Thread.CurrentThread().GetName() + " exc:");
                    new Exception().PrintStackTrace(System.@out);
                }

                throw new FakeIOException();
            }
        }
    }

    // TODO: can be super slow in pathological cases (merge config?)
    public virtual void TestMergeExceptionIsTragic()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        AtomicBoolean didFail = new AtomicBoolean();
        dir.FailOn(new AnonymousFailure2());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        MergePolicy mp = iwc.GetMergePolicy();
        if (mp is TieredMergePolicy)
        {
            TieredMergePolicy tmp = (TieredMergePolicy)(mp);
            if (tmp.GetMaxMergedSegmentMB() < 0.2)
            {
                tmp.SetMaxMergedSegmentMB(0.2);
            }
        }

        MergeScheduler ms = iwc.GetMergeScheduler();
        if (ms is ConcurrentMergeScheduler)
        {
            ((ConcurrentMergeScheduler)(ms)).SetSuppressExceptions();
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        while (true)
        {
            try
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("field", "string", Field.Store.NO));
                w.AddDocument(doc);
                if (Random().NextInt(10) == 7)
                {
                    // Flush new segment:
                    DirectoryReader.Open(w).Dispose();
                }
            }
            catch (ObjectDisposedException ace)
            {
                // OK: e.g. CMS hit the exc in BG thread and closed the writer
                break;
            }
            catch (FakeIOException fioe)
            {
                // OK: e.g. SMS hit the exception
                break;
            }
            catch (InvalidOperationException ise)
            {
                // OK: Merge-on-refresh refuses to run because IndexWriter hit a tragedy
                break;
            }
        }

        AssertNotNull(w.GetTragicException());
        AssertFalse(w.IsOpen());
        AssertTrue(didFail.Get());
        if (ms is ConcurrentMergeScheduler)
        {
            // Sneaky: CMS's merge thread will be concurrently rolling back IW due
            // to the tragedy, with this main thread, so we have to wait here
            // to ensure the rollback has finished, else MDW still sees open files:
            ((ConcurrentMergeScheduler)(ms)).Sync();
        }

        dir.Dispose();
    }

    private sealed class AnonymousFailure2 : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (Random().NextInt(10) != 0)
            {
                return;
            }

            if (didFail.Get())
            {
                // Already failed
                return;
            }

            if (CallStackContainsAnyOf("merge"))
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: now fail; thread=" + Thread.CurrentThread().GetName() + " exc:");
                    new Exception().PrintStackTrace(System.@out);
                }

                didFail.Set(true);
                throw new FakeIOException();
            }
        }
    }

    public virtual void TestOnlyRollbackOnceOnException()
    {
        AtomicBoolean once = new AtomicBoolean(false);
        InfoStream stream = new AnonymousInfoStream3(once);
        try
        {
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            {
                using (Org.Apache.Lucene.Index.IndexWriter writer = new AnonymousOrgApacheLuceneIndexIndexWriter1(dir, NewIndexWriterConfig().SetInfoStream(stream)))
                {
                    writer.Rollback();
                    Fail();
                }
            }
        }
        catch (Exception e)
        {
            AssertEquals("boom", e.GetMessage());
            AssertEquals("has suppressed exceptions: " + DummyArrays.ToString(e.GetSuppressed()), 0, e.GetSuppressed().length);
            AssertNull(e.GetCause());
        }
    }

    private sealed class AnonymousInfoStream3 : InfoStream
    {
        public override void Message(string component, string message)
        {
            if ("TP".Equals(component) && "rollback before checkpoint".Equals(message))
            {
                if (once.CompareAndSet(false, true))
                {
                    throw new Exception("boom");
                }
                else
                {
                    throw new InvalidOperationException("has been rolled back twice");
                }
            }
        }

        public override bool IsEnabled(string component)
        {
            return "TP".Equals(component);
        }

        public override void Dispose()
        {
        }

        private readonly AtomicBoolean once;
        public AnonymousInfoStream3(AtomicBoolean once)
        {
            this.once = once;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter1 : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }

    public virtual void TestExceptionOnSyncMetadata()
    {
        using (MockDirectoryWrapper dir = NewMockDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCommitOnClose(false));
            writer.Commit();
            AtomicBoolean maybeFailDelete = new AtomicBoolean(false);
            Func<boolean> failDelete = (() => Random().NextBoolean() && maybeFailDelete.Get());
            dir.FailOn(new AnonymousFailure3());
            for (int i = 0; i < 5; i++)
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
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            try
            {
                writer.Commit();
                Fail();
            }
            catch (Exception e)
            {
                AssertEquals("boom", e.GetMessage());
            }

            try
            {
                maybeFailDelete.Set(true);
                writer.Rollback();
            }
            catch (Exception e)
            {
                AssertEquals("bang", e.GetMessage());
            }

            maybeFailDelete.Set(false);
            AssertTrue(writer.IsClosed());
            AssertTrue(DirectoryReader.IndexExists(dir));
            DirectoryReader.Open(dir).Dispose();
        }
    }

    private sealed class AnonymousFailure3 : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(MockDirectoryWrapper), "syncMetaData") && CallStackContains(typeof(SegmentInfos), "finishCommit"))
            {
                throw new Exception("boom");
            }
            else if (failDelete.GetAsBoolean() && CallStackContains(typeof(Org.Apache.Lucene.Index.IndexWriter), "rollbackInternalNoCommit") && CallStackContains(typeof(IndexFileDeleter), "deleteFiles"))
            {
                throw new Exception("bang");
            }
        }
    }

    public virtual void TestExceptionJustBeforeFlushWithPointValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer6(Analyzer.PER_FIELD_REUSE_STRATEGY);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer).SetCommitOnClose(false).SetMaxBufferedDocs(3);
        MergePolicy mp = iwc.GetMergePolicy();
        iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", MatchAllDocsQuery.New(), mp));
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, iwc, Random());
        Org.Apache.Lucene.Document.Document newdoc = new Org.Apache.Lucene.Document.Document();
        newdoc.Add(NewTextField("crash", "do it on token 4", Field.Store.NO));
        newdoc.Add(new IntPoint("int", 42));
        ExpectThrows(typeof(System.IO.IOException), (() => w.AddDocument(newdoc)));
        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader(false, false);
        LeafReader onlyReader = GetOnlyLeafReader(r);
        // we mark the failed doc as deleted
        AssertEquals(onlyReader.NumDeletedDocs(), 1);
        // there are not points values (rather than an empty set of values)
        AssertNull(onlyReader.GetPointValues("field"));
        onlyReader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer6 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            TokenStream stream = new CrashingFilter(fieldName, tokenizer);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}