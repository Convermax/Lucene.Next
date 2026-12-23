using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using static Lucene.Tests.Store.MockDirectoryWrapper;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Search.Similarities;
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
using System.Collections;

namespace Lucene.Index;
[SuppressCodecs("SimpleText")]
public class TestIndexWriterExceptions : LuceneTestCase
{
    private record DocCopyIterator(Lucene.Document.Document doc, int count) : IEnumerable<Lucene.Document.Document>
    {
        internal static readonly FieldType custom1 = new FieldType(TextField.TYPE_NOT_STORED);
        internal static readonly FieldType custom2 = new FieldType();
        internal static readonly FieldType custom3 = new FieldType();
        internal static readonly FieldType custom4 = new FieldType(StringField.TYPE_NOT_STORED);
        internal static readonly FieldType custom5 = new FieldType(TextField.TYPE_STORED);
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

        public virtual IEnumerator<Lucene.Document.Document> GetEnumerator()
        {
            return new AnonymousIEnumerator(this);
        }

        private sealed class AnonymousIEnumerator : IEnumerator<Lucene.Document.Document>
        {
            internal int upto;
            public Lucene.Document.Document Current => this.pclass.doc;
            object System.Collections.IEnumerator.Current => Current;
            public bool MoveNext()
            {
                if (upto < this.pclass.count)
                {
                    upto++;
                    return true;
                }
                return false;
            }
            public void Reset() => upto = 0;
            public void Dispose() { }

            private readonly DocCopyIterator pclass;
            public AnonymousIEnumerator(DocCopyIterator pclass)
            {
                this.pclass = pclass;
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private class IndexerThread : ThreadWrapper
    {
        internal Lucene.Index.IndexWriter writer;
        internal readonly Random r = new Random(Random().NextInt());
        internal volatile Exception failure;
        public IndexerThread(TestIndexWriterExceptions pclass, int i, Lucene.Index.IndexWriter writer)
        {
            this.pclass = pclass;
            SetName("Indexer " + i);
            this.writer = writer;
        }

        public override void Run()
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
            Lucene.Document.Field idField = NewField(r, "id", "", DocCopyIterator.custom2);
            doc.Add(idField);
            int maxIterations = 250;
            int iterations = 0;
            do
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: IndexerThread: cycle");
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
                        DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": EXC: ");
                        re.PrintStackTrace(DummySystem.@out);
                    }

                    try
                    {
                        TestUtil.CheckIndex(writer.GetDirectory());
                    }
                    catch (System.IO.IOException ioe)
                    {
                        DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": unexpected exception1");
                        ioe.PrintStackTrace(DummySystem.@out);
                        failure = ioe;
                        break;
                    }
                }
                /*catch (Exception t)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": unexpected exception2");
                    t.PrintStackTrace(DummySystem.@out);
                    failure = t;
                    break;
                }*/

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
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": unexpected exception3");
                    t.PrintStackTrace(DummySystem.@out);
                    failure = t;
                    break;
                }
            }
            while (++iterations < maxIterations);
        }

        private readonly TestIndexWriterExceptions pclass;
    }

    internal ThreadLocal<ThreadWrapper> doFail = new ThreadLocal<ThreadWrapper>();
    private class TestPoint1 /*: RandomIndexWriter.TestPoint*/
    {
        internal Random r = new Random(Random().NextInt());
        public virtual void Apply(string name)
        {
            if (this.pclass.doFail.Value != null && !name.Equals("startDoFlush") && r.NextInt(40) == 17)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOW FAIL: " + name);
                    new Exception().PrintStackTrace(DummySystem.@out);
                }

                throw new Exception(Thread.CurrentThread.GetName() + ": intentionally failing at " + name);
            }
        }

        public TestPoint1(TestIndexWriterExceptions pclass)
        {
            this.pclass = pclass;
        }

        private readonly TestIndexWriterExceptions pclass;
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRandomExceptions()
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: start testRandomExceptions");
        }

        Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false);// disable workflow checking as we forcefully close() in exceptional cases.
        Lucene.Index.IndexWriter writer = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetRAMBufferSizeMB(0.1).SetMergeScheduler(new ConcurrentMergeScheduler()), new TestPoint1(this).Apply);
        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
        // writer.setMaxBufferedDocs(10);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: initial commit");
        }

        writer.Commit();
        IndexerThread thread = new IndexerThread(this, 0, writer);
        thread.Run();
        if (thread.failure != null)
        {
            thread.failure.PrintStackTrace(DummySystem.@out);
            Fail("thread " + thread.GetName() + ": hit unexpected failure");
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: commit after thread start");
        }

        writer.Commit();
        try
        {
            writer.Dispose();
        }
        catch (Exception t)
        {
            DummySystem.@out.Println("exception during close:");
            t.PrintStackTrace(DummySystem.@out);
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
        Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false);// disable workflow checking as we forcefully close() in exceptional cases.
        Lucene.Index.IndexWriter writer = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetRAMBufferSizeMB(0.2).SetMergeScheduler(new ConcurrentMergeScheduler()), new TestPoint1(this).Apply);
        ((ConcurrentMergeScheduler)(writer.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
        // writer.setMaxBufferedDocs(10);
        writer.Commit();
        int NUM_THREADS = 4;
        IndexerThread[] threads = new IndexerThread[NUM_THREADS];
        for (int i = 0; i < NUM_THREADS; i++)
        {
            threads[i] = new IndexerThread(this, i, writer);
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
            DummySystem.@out.Println("exception during close:");
            t.PrintStackTrace(DummySystem.@out);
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
    private sealed class TestPoint2 /*: RandomIndexWriter.TestPoint*/
    {
        internal bool doFail;
        public void Apply(string name)
        {
            if (doFail && name.Equals("DocumentsWriterPerThread addDocuments start"))
                throw new Exception("intentionally failing");
        }
    }

    private static readonly string CRASH_FAIL_MESSAGE = "I'm experiencing problems";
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
        Lucene.Store.Directory dir = NewDirectory();
        TestPoint2 testPoint = new TestPoint2();
        Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), testPoint.Apply);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a field", Field.Store.YES));
        w.AddDocument(doc);
        testPoint.doFail = true;
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            w.AddDocument(doc);
        }));
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1208
    public virtual void TestExceptionJustBeforeFlush()
    {
        Lucene.Store.Directory dir = NewDirectory();
        AtomicBoolean doCrash = new AtomicBoolean();
        Analyzer analyzer = new AnonymousAnalyzer(Analyzer.PER_FIELD_REUSE_STRATEGY, doCrash);
        Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2), new TestPoint1(this).Apply);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a field", Field.Store.YES));
        w.AddDocument(doc);
        Lucene.Document.Document crashDoc = new Lucene.Document.Document();
        crashDoc.Add(NewTextField("crash", "do it on token 4", Field.Store.YES));
        doCrash.Set(true);
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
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

        private readonly Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy;
        private readonly AtomicBoolean doCrash;
        public AnonymousAnalyzer(Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy, AtomicBoolean doCrash) : base(reuseStrategy)
        {
            this.doCrash = doCrash;
        }
    }

    private sealed class TestPoint3 /*: RandomIndexWriter.TestPoint*/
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        cms.SetSuppressExceptions();
        conf.SetMergeScheduler(cms);
        ((LogMergePolicy)(conf.GetMergePolicy())).SetMergeFactor(2);
        ((LogMergePolicy)(conf.GetMergePolicy())).SetTargetSearchConcurrency(1);
        TestPoint3 testPoint = new TestPoint3();
        Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, conf, testPoint.Apply);
        testPoint.doFail = true;
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a field", Field.Store.YES));
        for (int i = 0; i < 10; i++)
        {
            try
            {
                w.AddDocument(doc);
            }
            catch (Exception _)
            {
                break;
            }
        }

        try
        {
            ((ConcurrentMergeScheduler)(w.GetConfig().GetMergeScheduler())).Sync();
        }
        catch (InvalidOperationException _)
        {
        }

        AssertTrue(testPoint.failed);
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1072
    public virtual void TestExceptionFromTokenStream()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new AnonymousAnalyzer1());
        conf.SetMaxBufferedDocs(Math.Max(3, conf.GetMaxBufferedDocs()));
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        Lucene.Document.Document brokenDoc = new Lucene.Document.Document();
        string contents = "aa bb cc dd ee ff gg hh ii jj kk";
        brokenDoc.Add(NewTextField("content", contents, Field.Store.NO));
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            writer.AddDocument(brokenDoc);
        }));
        // Make sure we can add another normal document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aa bb cc dd", Field.Store.NO));
        writer.AddDocument(doc);
        // Make sure we can add another normal document
        doc = new Lucene.Document.Document();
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

        public AnonymousTokenFilter(TokenStream input) : base(input)
        {
        }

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
                if (CallStackContainsAnyOf("Flush") && false == CallStackContainsAnyOf("FinishDocument") && count++ >= 30)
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
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string contents = "aa bb cc dd ee ff gg hh ii jj kk";
        doc.Add(NewTextField("content", contents, Field.Store.NO));
        bool hitError = false;
        writer.AddDocument(doc);
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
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
                DummySystem.@out.Println("TEST: cycle i=" + i);
            }

            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMergePolicy(NewLogMergePolicy()));
            // don't allow a sudden merge to clean up the deleted
            // doc below:
            LogMergePolicy lmp = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
            lmp.SetMergeFactor(Math.Max(lmp.GetMergeFactor(), 5));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            writer.AddDocument(doc);
            writer.AddDocument(doc);
            doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
            doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
            Lucene.Index.IndexWriter finalWriter = writer;
            Lucene.Document.Document finalDoc = doc;
            System.IO.IOException ioe = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => finalWriter.AddDocument(finalDoc)));
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: hit expected exception");
                ioe.PrintStackTrace(DummySystem.@out);
            }

            if (0 == i)
            {
                doc = new Lucene.Document.Document();
                doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                writer.AddDocument(doc);
                writer.AddDocument(doc);
            }

            writer.Dispose();
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: open reader");
            }

            IndexReader reader = DirectoryReader.Open(dir);
            if (i == 0)
            {
                int subexpected = 5;
                AssertEquals(subexpected, reader.DocFreq(new Term("contents", "here")));
                AssertEquals(subexpected, reader.MaxDoc());
                int subnumDel = 0;
                Bits liveDocs = MultiBits.GetLiveDocs(reader);
                AssertNotNull(liveDocs);
                StoredFields substoredFields = reader.StoredFields();
                TermVectors subtermVectors = reader.TermVectors();
                for (int j = 0; j < reader.MaxDoc(); j++)
                {
                    if (!liveDocs[j])
                        subnumDel++;
                    else
                    {
                        substoredFields.Document(j);
                        Fields? dummy = subtermVectors[j];
                    }
                }

                AssertEquals(1, subnumDel);
            }

            reader.Dispose();
            writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10));
            doc = new Lucene.Document.Document();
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
                Fields? dummy = termVectors[j];
            }

            reader.Dispose();
            AssertEquals(0, numDel);
            dir.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public AnonymousAnalyzer2(ReuseStrategy reuseStrategy) : base(reuseStrategy)
        {
        }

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
            using (Lucene.Store.Directory dir = NewDirectory())
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(-1).SetRAMBufferSizeMB(Random().NextBoolean() ? 0.00001 : int.MaxValue).SetMergePolicy(new AnonymousFilterMergePolicy(NoMergePolicy.INSTANCE))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                writer.AddDocument(doc);
                doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
                doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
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
        public AnonymousAnalyzer3(ReuseStrategy reuseStrategy) : base(reuseStrategy)
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            return new TokenStreamComponents(tokenizer, new CrashingFilter(fieldName, tokenizer));
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy(MergePolicy @in) : base(@in)
        {
        }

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
            Lucene.Store.Directory dir = NewDirectory();
            {
                Lucene.Index.IndexWriter subwriter = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(int.MaxValue).SetRAMBufferSizeMB(-1).SetMergePolicy(new AnonymousFilterMergePolicy1(NoMergePolicy.INSTANCE)));
                int finalI = i;
                ThreadWrapper[] threads = new ThreadWrapper[NUM_THREAD];
                for (int t = 0; t < NUM_THREAD; t++)
                {
                    threads[t] = new AnonymousThreadWrapper(NUM_ITER, subwriter, finalI);
                    threads[t].Start();
                }

                for (int t = 0; t < NUM_THREAD; t++)
                    threads[t].Join();
                subwriter.Dispose();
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
                    Fields? dummy = termVectors[j];
                }
            }

            reader.Dispose();
            AssertEquals(NUM_THREAD * NUM_ITER, numDel);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10));
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
                Fields? dummy = termVectors[j];
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public AnonymousAnalyzer4(ReuseStrategy reuseStrategy) : base(reuseStrategy)
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            return new TokenStreamComponents(tokenizer, new CrashingFilter(fieldName, tokenizer));
        }
    }

    private sealed class AnonymousFilterMergePolicy1 : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy1(MergePolicy @in) : base(@in)
        {
        }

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
        public override void Run()
        {
            try
            {
                for (int iter = 0; iter < NUM_ITER; iter++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                    writer.AddDocument(doc);
                    writer.AddDocument(doc);
                    doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
                    doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
                    ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
                    {
                        writer.AddDocument(doc);
                    }));
                    if (0 == finalI)
                    {
                        Lucene.Document.Document extraDoc = new Lucene.Document.Document();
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
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": ERROR: hit unexpected exception");
                    t.PrintStackTrace(DummySystem.@out);
                }

                Fail();
            }
        }

        private readonly int NUM_ITER;
        private readonly Lucene.Index.IndexWriter writer;
        private readonly int finalI;
        public AnonymousThreadWrapper(int NUM_ITER, Lucene.Index.IndexWriter writer, int finalI)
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
                if (CallStackContains(typeof(MockDirectoryWrapper), "Sync"))
                {
                    didFail = true;
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: now throw exc:");
                        new Exception().PrintStackTrace(DummySystem.@out);
                    }

                    throw new System.IO.IOException("now failing on purpose during sync");
                }
            }
        }
    }

    // TODO: these are also in TestIndexWriter... add a simple doc-writing method
    // like this to LuceneTestCase?
    private void AddDoc(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    // LUCENE-1044: test exception during sync
    public virtual void TestExceptionDuringSync()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        FailOnlyInSync failure = new FailOnlyInSync();
        dir.FailOn(failure);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(5)));
        failure.SetDoFail();
        for (int i = 0; i < 23; i++)
        {
            AddDoc(writer);
            if ((i - 1) % 2 == 0)
            {
                ExpectThrows(typeof(System.IO.IOException), (() => writer.Commit()));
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
        internal static readonly string PREPARE_STAGE = "PrepareCommit";
        internal static readonly string FINISH_STAGE = "FinishCommit";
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
            bool isDelete = CallStackContains(typeof(MockDirectoryWrapper), "DeleteFile");
            bool isSyncMetadata = CallStackContains(typeof(MockDirectoryWrapper), "SyncMetaData");
            bool isInGlobalFieldMap = CallStackContains(typeof(SegmentInfos), "WriteGlobalFieldMap");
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
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", "a field", Field.Store.YES));
            w.AddDocument(doc);
            dir.FailOn(failure);
            ExpectThrows<Exception>(typeof(Exception), (() =>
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
        Lucene.Store.Directory startDir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy());
        ((LogMergePolicy)(conf.GetMergePolicy())).SetMergeFactor(100);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(startDir, conf);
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
                DummySystem.@out.Println("\nTEST: iter " + i);
            }

            MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(startDir));
            conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler());
            ((ConcurrentMergeScheduler)(conf.GetMergeScheduler())).SetSuppressExceptions();
            w = new Lucene.Index.IndexWriter(dir, conf);
            dir.SetRandomIOExceptionRate(0.5);
            try
            {
                w.ForceMerge(1);
            }
            catch (InvalidOperationException _)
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
            catch (InvalidOperationException _)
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetInfoStream(new AnonymousInfoStream(thrown)));
        ExpectThrows<OutOfMemoryException>(typeof(OutOfMemoryException), (() =>
        {
            writer.Dispose();
        }));
        // throws IllegalStateEx w/o bug fix
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream : InfoStream
    {
        private AtomicBoolean thrown;

        public AnonymousInfoStream(AtomicBoolean thrown)
        {
            this.thrown = thrown;
        }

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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetInfoStream(new AnonymousInfoStream1(thrown)));
        writer.AddDocument(new Lucene.Document.Document());
        ExpectThrows<OutOfMemoryException>(typeof(OutOfMemoryException), (() =>
        {
            writer.Commit();
        }));
        try
        {
            writer.Dispose();
        }
        catch (ArgumentException _)
        {
        }

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            writer.AddDocument(new Lucene.Document.Document());
        }));
        // IW should have done rollback() during close, since it hit OOME, and so no index should exist:
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream1 : InfoStream
    {
        private AtomicBoolean thrown;

        public AnonymousInfoStream1(AtomicBoolean thrown)
        {
            this.thrown = thrown;
        }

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
    private sealed class TestPoint4 /*: RandomIndexWriter.TestPoint*/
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
        Lucene.Store.Directory dir = NewDirectory();
        TestPoint4 testPoint = new TestPoint4();
        Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), testPoint.Apply);
        AddDoc(w);
        testPoint.doFail = true;
        ExpectThrows<Exception>(typeof(Exception), (() =>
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
        Lucene.Index.IndexWriter writer = null;
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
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
        Lucene.Store.IndexOutput @out = dir.CreateOutput(IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", 1 + gen), NewIOContext(Random()));
        @out.CopyBytes(@in, @in.Length() - 1);
        byte b = @in.ReadByte();
        @out.WriteByte((byte)((1 + b)));
        @out.Dispose();
        @in.Dispose();
        ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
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
        Lucene.Index.IndexWriter writer = null;
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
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
        Lucene.Store.IndexOutput @out = dir.CreateOutput(fileNameOut, NewIOContext(Random()));
        long length = @in.Length();
        for (int i = 0; i < length - 1; i++)
        {
            @out.WriteByte(@in.ReadByte());
        }

        @in.Dispose();
        @out.Dispose();
        dir.DeleteFile(fileNameIn);
        ExpectThrows<Exception>(typeof(Exception), (() =>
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
        Lucene.Index.IndexWriter writer = null;
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetUseCompoundFile(true));
        // Force creation of CFS:
        writer.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        writer.GetConfig().GetCodec().CompoundFormat().SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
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
        ExpectThrows<Exception>(typeof(Exception), (() =>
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
            for (int j = 0; j < num; j++)
            {
                foreach (FailOnTermVectors failure in failures)
                {
                    MockDirectoryWrapper dir = NewMockDirectory();
                    Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
                    dir.FailOn(failure);
                    int numDocs = 10 + Random().NextInt(30);
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        // random TV
                        Lucene.Document.Field field = NewTextField(Random(), "field", "a field", Field.Store.YES);
                        doc.Add(field);
                        try
                        {
                            w.AddDocument(doc);
                            AssertFalse(field.FieldType().StoreTermVectors);
                        }
                        catch (Exception e)
                        {
                            AssertTrue(e.GetMessage().StartsWith(FailOnTermVectors.EXC_MSG));
                            // This is an aborting exception, so writer is closed:
                            AssertTrue(w.IsDeleterClosed());
                            AssertTrue(w.IsClosed());
                            dir.Dispose();
                            goto continueIters;
                        }

                        if (Random().NextInt(20) == 0)
                        {
                            w.Commit();
                            TestUtil.CheckIndex(dir);
                        }
                    }

                    Lucene.Document.Document document = new Lucene.Document.Document();
                    document.Add(new TextField("field", "a field", Field.Store.YES));
                    w.AddDocument(document);
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        Lucene.Document.Field field = NewTextField(Random(), "field", "a field", Field.Store.YES);
                        doc.Add(field);
                        // random TV
                        try
                        {
                            w.AddDocument(doc);
                            AssertFalse(field.FieldType().StoreTermVectors);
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

                    document = new Lucene.Document.Document();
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

                continueIters:;
            }
    }

    private class FailOnTermVectors : MockDirectoryWrapper.Failure
    {
        internal static readonly string INIT_STAGE = "InitTermVectorsWriter";
        internal static readonly string AFTER_INIT_STAGE = "FinishDocument";
        internal static readonly string EXC_MSG = "FOTV";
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs1 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs1; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        IList<Lucene.Document.Document> docs = new List<Lucene.Document.Document>();
        for (int docCount = 0; docCount < 7; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            docs.Add(doc);
            doc.Add(NewStringField("id", docCount + "", Field.Store.NO));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.NO));
            if (docCount == 4)
            {
                MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
                tokenizer.SetReader(new System.IO.StringReader("crash me on the 4th token"));
                tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
                Lucene.Document.Field f = new Lucene.Document.Field("crash", new CrashingFilter("crash", tokenizer), TextField.TYPE_NOT_STORED);
                doc.Add(f);
            }
        }

        System.IO.IOException expected = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            w.AddDocuments(docs);
        }));
        AssertEquals(CRASH_FAIL_MESSAGE, expected.GetMessage());
        int numDocs2 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs2; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs1 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs1; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        // Use addDocs (no exception) to get docs in the index:
        IList<Lucene.Document.Document> docs = new List<Lucene.Document.Document>();
        int numDocs2 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs2; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            docs.Add(doc);
            doc.Add(NewStringField("subid", "subs", Field.Store.NO));
            doc.Add(NewStringField("id", docCount + "", Field.Store.NO));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.NO));
        }

        w.AddDocuments(docs);
        int numDocs3 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs3; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("content", "good content", Field.Store.NO));
            w.AddDocument(doc);
        }

        docs.Clear();
        int limit = TestUtil.NextInt(Random(), 2, 25);
        int crashAt = Random().NextInt(limit);
        for (int docCount = 0; docCount < limit; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            docs.Add(doc);
            doc.Add(NewStringField("id", docCount + "", Field.Store.NO));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.NO));
            if (docCount == crashAt)
            {
                MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
                tokenizer.SetReader(new System.IO.StringReader("crash me on the 4th token"));
                tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
                Lucene.Document.Field f = new Lucene.Document.Field("crash", new CrashingFilter("crash", tokenizer), TextField.TYPE_NOT_STORED);
                doc.Add(f);
            }
        }

        System.IO.IOException expected = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            w.UpdateDocuments(new Term("subid", "subs"), docs);
        }));
        AssertEquals(CRASH_FAIL_MESSAGE, expected.GetMessage());
        int numDocs4 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs4; docCount++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            // set to null value
            string value = null;
            doc.Add(new StoredField("foo", value));
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null string value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredFieldReuse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field theField = new StoredField("foo", "hello", StoredField.TYPE);
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            // set to null value
            theField.SetStringValue(null);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null byte[] value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            // set to null value
            byte[] v = null;
            Lucene.Document.Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null byte[] value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesFieldReuse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field theField = new StoredField("foo", new BytesRef("hello").bytes);
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            // set to null value
            byte[] v = null;
            theField.SetBytesValue(v);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null bytesref value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesRefField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            // set to null value
            BytesRef v = null;
            Lucene.Document.Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null bytesref value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesRefFieldReuse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field theField = new StoredField("foo", new BytesRef("hello"));
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            // set to null value
            BytesRef v = null;
            theField.SetBytesValue(v);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null data input value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredDataInputField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            // set to null value
            StoredFieldDataInput v = null;
            Lucene.Document.Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrazyPositionIncrementGap()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer5();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            doc.Add(NewTextField("foo", "bar", Field.Store.NO));
            doc.Add(NewTextField("foo", "bar", Field.Store.NO));
            iw.AddDocument(doc);
        }));
        AssertNull(iw.GetTragicException());
        iw.Dispose();
        // make sure we see our good doc
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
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
        public UOEDirectory() : base(new ByteBuffersDirectory())
        {
        }

        public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
        {
            if (doFail && name.StartsWith("segments_"))
            {
                if (CallStackContainsAnyOf("ReadCommit", "ReadLatestCommit"))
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
        Lucene.Store.Directory d = new MockDirectoryWrapper(Random(), uoe);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        iw.Dispose();
        uoe.doFail = true;
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(null));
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
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        // add a document
        iw.AddDocument(doc);
        iw.Commit();
        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        AssertEquals(1, ir.NumDocs());
        ir.Dispose();
        iw.Dispose();
        // Open and close the index a few times
        for (int i = 0; i < 10; i++)
        {
            failure.SetDoFail();
            iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            try
            {
                iw = new Lucene.Index.IndexWriter(dir, iwc);
            }
            catch (InvalidOperationException ex)
            {
                // This is fine: we tripped IW's assert that all files it's about to fsync do exist:
                AssertTrue(ex.GetMessage().Matches("file .* does not exist; files=\\[.*\\]"));
            }
            catch (Lucene.Index.CorruptIndexException _)
            {
                // Exceptions are fine - we are running out of file handlers here
                continue;
            }
            catch (FileNotFoundException _)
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
    [Nightly]
    public virtual void TestTooManyTokens()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        doc.Add(new Lucene.Document.Field("foo", new AnonymousTokenStream(), ft));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            iw.AddDocument(doc);
        }));
        AssertTrue(expected.GetMessage().Contains("too many tokens"));
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        internal CharTermAttribute termAtt;
        internal PositionIncrementAttribute posIncAtt;
        internal long num = 0;

        public AnonymousTokenStream()
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (num == int.MaxValue + 1l)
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
                DummySystem.@out.Println("indexed: " + num);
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
        Lucene.Store.Directory dir = NewMockDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
        iwc.SetInfoStream(evilInfoStream);
        // TODO: cutover to RandomIndexWriter.mockIndexWriter?
        Lucene.Index.IndexWriter iw = new AnonymousLuceneIndexIndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        for (int i = 0; i < 10; i++)
        {
            iw.AddDocument(doc);
        }

        iw.Commit();
        iw.AddDocument(doc);
        // pool readers
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(iw);
        // sometimes sneak in a pending commit: we don't want to leak a file handle to that segments_N
        if (Random().NextBoolean())
        {
            iw.PrepareCommit();
        }

        Exception expected = ExpectThrows<Exception>(typeof(Exception), (() =>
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

    private sealed class AnonymousLuceneIndexIndexWriter : Lucene.Index.IndexWriter
    {
        public AnonymousLuceneIndexIndexWriter(Store.Directory d, IndexWriterConfig conf) : base(d, conf)
        {
        }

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
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
            Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            for (int i = 0; i < 10; i++)
            {
                iw.AddDocument(doc);
            }

            iw.Commit();
            iw.AddDocument(doc);
            // pool readers
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(iw);
            // sometimes sneak in a pending commit: we don't want to leak a file handle to that segments_N
            if (Random().NextBoolean())
            {
                iw.PrepareCommit();
            }

            try
            {
                iw.Rollback();
            }
            catch (FakeIOException _)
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

            if (CallStackContainsAnyOf("RollbackInternal"))
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now fail; thread=" + Thread.CurrentThread.GetName() + " exc:");
                    new Exception().PrintStackTrace(DummySystem.@out);
                }

                throw new FakeIOException();
            }
        }
    }

    // TODO: can be super slow in pathological cases (merge config?)
    [Nightly]
    public virtual void TestMergeExceptionIsTragic()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        AtomicBoolean didFail = new AtomicBoolean();
        dir.FailOn(new AnonymousFailure2(didFail));
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        MergePolicy mp = iwc.GetMergePolicy();
        if (mp is TieredMergePolicy tmp)
        {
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

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        while (true)
        {
            try
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewStringField("field", "string", Field.Store.NO));
                w.AddDocument(doc);
                if (Random().NextInt(10) == 7)
                {
                    // Flush new segment:
                    DirectoryReader.Open(w).Dispose();
                }
            }
            catch (ObjectDisposedException _)
            {
                // OK: e.g. CMS hit the exc in BG thread and closed the writer
                break;
            }
            catch (FakeIOException _)
            {
                // OK: e.g. SMS hit the exception
                break;
            }
            catch (InvalidOperationException _)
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
        private AtomicBoolean didFail;

        public AnonymousFailure2(AtomicBoolean didFail)
        {
            this.didFail = didFail;
        }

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

            if (CallStackContainsAnyOf("Merge"))
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now fail; thread=" + Thread.CurrentThread.GetName() + " exc:");
                    new Exception().PrintStackTrace(DummySystem.@out);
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
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter writer = new AnonymousLuceneIndexIndexWriter1(dir, NewIndexWriterConfig().SetInfoStream(stream)))
            {
                Exception e = ExpectThrows(typeof(Exception), (() => writer.Rollback()));
                AssertEquals("boom", e.GetMessage());
                AssertEquals("has suppressed exceptions: " + DummyArrays.ToString(e.GetSuppressed()), 0, e.GetSuppressed().Length);
                AssertNull(e.GetCause());
            }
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

    private sealed class AnonymousLuceneIndexIndexWriter1 : Lucene.Index.IndexWriter
    {
        public AnonymousLuceneIndexIndexWriter1(Store.Directory d, IndexWriterConfig conf) : base(d, conf)
        {
        }

        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }

    public virtual void TestExceptionOnSyncMetadata()
    {
        using (MockDirectoryWrapper dir = NewMockDirectory())
        {
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCommitOnClose(false));
            writer.Commit();
            AtomicBoolean maybeFailDelete = new AtomicBoolean(false);
            Func<bool> failDelete = (() => Random().NextBoolean() && maybeFailDelete.Get());
            dir.FailOn(new AnonymousFailure3(failDelete));
            for (int i = 0; i < 5; i++)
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
                writer.AddDocument(new Lucene.Document.Document());
            }

            Exception expected = ExpectThrows(typeof(Exception), (() =>
            {
                writer.Commit();
            }));
            AssertEquals("boom", expected.GetMessage());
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
        private Func<bool> failDelete;

        public AnonymousFailure3(Func<bool> failDelete)
        {
            this.failDelete = failDelete;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(MockDirectoryWrapper), "SyncMetaData") && CallStackContains(typeof(SegmentInfos), "FinishCommit"))
            {
                throw new Exception("boom");
            }
            else if (failDelete() && CallStackContains(typeof(Lucene.Index.IndexWriter), "RollbackInternalNoCommit") && CallStackContains(typeof(IndexFileDeleter), "DeleteFiles"))
            {
                throw new Exception("bang");
            }
        }
    }

    public virtual void TestPerFieldFinishExceptionDoesNotCorruptStoredFields()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetSimilarity(new AnonymousBM25Similarity());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);

        Lucene.Document.Document bad = new Lucene.Document.Document();
        bad.Add(new TextField("text", "hello world", Field.Store.NO));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => w.AddDocument(bad));

        w.Commit();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousBM25Similarity() : BM25Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return 0; // invalid return that triggers an exception
        }
    }

    public virtual void TestExceptionJustBeforeFlushWithPointValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer6(Analyzer.PER_FIELD_REUSE_STRATEGY);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer).SetCommitOnClose(false).SetMaxBufferedDocs(3);
        MergePolicy mp = iwc.GetMergePolicy();
        iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.INSTANCE, mp));
        Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, iwc, Random());
        Lucene.Document.Document newdoc = new Lucene.Document.Document();
        newdoc.Add(NewTextField("crash", "do it on token 4", Field.Store.NO));
        newdoc.Add(new IntPoint("int", 42));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => w.AddDocument(newdoc)));
        Lucene.Index.DirectoryReader r = w.GetReader(false, false);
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
        public AnonymousAnalyzer6(ReuseStrategy reuseStrategy) : base(reuseStrategy)
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            TokenStream stream = new CrashingFilter(fieldName, tokenizer);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }
}