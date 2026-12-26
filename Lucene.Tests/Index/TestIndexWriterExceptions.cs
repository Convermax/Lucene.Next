using System.Collections;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Tests.Store.MockDirectoryWrapper;

namespace Lucene.Index;

[SuppressCodecs("SimpleText")]
public class TestIndexWriterExceptions : LuceneTestCase
{
    private record DocCopyIterator(Document Doc, int Count) : IEnumerable<Document>
    {
        internal static readonly FieldType custom1 = new FieldType(TextField.TypeNotStored);
        internal static readonly FieldType custom2 = new FieldType();
        internal static readonly FieldType custom3 = new FieldType();
        internal static readonly FieldType custom4 = new FieldType(StringField.TypeNotStored);
        internal static readonly FieldType custom5 = new FieldType(TextField.TypeStored);
        static DocCopyIterator()
        {
            custom1.StoreTermVectors = true;
            custom1.StoreTermVectorPositions = true;
            custom1.StoreTermVectorOffsets = true;
            custom2.IsStored = true;
            custom2.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
            custom3.IsStored = true;
            custom4.StoreTermVectors = true;
            custom4.StoreTermVectorPositions = true;
            custom4.StoreTermVectorOffsets = true;
            custom5.StoreTermVectors = true;
            custom5.StoreTermVectorPositions = true;
            custom5.StoreTermVectorOffsets = true;
        }

        public virtual IEnumerator<Document> GetEnumerator()
        {
            return new AnonymousIEnumerator(this);
        }

        private sealed class AnonymousIEnumerator : IEnumerator<Document>
        {
            internal int upto;
            public Document Current => this.pclass.Doc;
            object IEnumerator.Current => Current;
            public bool MoveNext()
            {
                if (upto < this.pclass.Count)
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

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private class IndexerThread : ThreadWrapper
    {
        internal IndexWriter writer;
        internal readonly Random r = new Random(Random().NextInt());
        internal volatile Exception failure;
        public IndexerThread(TestIndexWriterExceptions pclass, int i, IndexWriter writer)
        {
            this.pclass = pclass;
            Name = "Indexer " + i;
            this.writer = writer;
        }

        public override void Run()
        {
            Document doc = new Document();
            doc.Add(NewTextField(r, "content1", "aaa bbb ccc ddd", Field.Store.Yes));
            doc.Add(NewField(r, "content6", "aaa bbb ccc ddd", DocCopyIterator.custom1));
            doc.Add(NewField(r, "content2", "aaa bbb ccc ddd", DocCopyIterator.custom2));
            doc.Add(NewField(r, "content3", "aaa bbb ccc ddd", DocCopyIterator.custom3));
            doc.Add(NewTextField(r, "content4", "aaa bbb ccc ddd", Field.Store.No));
            doc.Add(NewStringField(r, "content5", "aaa bbb ccc ddd", Field.Store.No));
            doc.Add(new NumericDocValuesField("numericdv", 5));
            doc.Add(new BinaryDocValuesField("binarydv", new BytesRef("hello")));
            doc.Add(new SortedDocValuesField("sorteddv", new BytesRef("world")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", new BytesRef("hellllo")));
            doc.Add(new SortedSetDocValuesField("sortedsetdv", new BytesRef("again")));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 10));
            doc.Add(new SortedNumericDocValuesField("sortednumericdv", 5));
            doc.Add(NewField(r, "content7", "aaa bbb ccc ddd", DocCopyIterator.custom4));
            Field idField = NewField(r, "id", "", DocCopyIterator.custom2);
            doc.Add(idField);
            int maxIterations = 250;
            int iterations = 0;
            do
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": TEST: IndexerThread: cycle");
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": EXC: ");
                        re.PrintStackTrace(JavaSystem.Out);
                    }

                    try
                    {
                        TestUtil.CheckIndex(writer.Directory);
                    }
                    catch (IOException ioe)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": unexpected exception1");
                        ioe.PrintStackTrace(JavaSystem.Out);
                        failure = ioe;
                        break;
                    }
                }
                /*catch (Exception t)
                {
                    JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": unexpected exception2");
                    t.PrintStackTrace(JavaSystem.Out);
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
                    JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": unexpected exception3");
                    t.PrintStackTrace(JavaSystem.Out);
                    failure = t;
                    break;
                }
            }
            while (++iterations < maxIterations);
        }

        private readonly TestIndexWriterExceptions pclass;
    }

    internal ThreadLocal<ThreadWrapper> doFail = new ThreadLocal<ThreadWrapper>();
    private class TestPoint1
    {
        internal Random r = new Random(Random().NextInt());
        public virtual void Apply(string name)
        {
            if (this.pclass.doFail.Value != null && !name.Equals("startDoFlush") && r.NextInt(40) == 17)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": NOW FAIL: " + name);
                    new Exception().PrintStackTrace(JavaSystem.Out);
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
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: start testRandomExceptions");
        }

        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false);// disable workflow checking as we forcefully close() in exceptional cases.
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.RAMBufferSizeMB = 0.1;
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        IndexWriter writer = RandomIndexWriter.MockIndexWriter(Random(), dir, iwc, new TestPoint1(this).Apply);
        ((ConcurrentMergeScheduler)writer.Config.MergeScheduler).SetSuppressExceptions();
        // writer.setMaxBufferedDocs(10);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: initial commit");
        }

        writer.Commit();
        IndexerThread thread = new IndexerThread(this, 0, writer);
        thread.Run();
        if (thread.failure != null)
        {
            thread.failure.PrintStackTrace(JavaSystem.Out);
            Fail("thread " + thread.Name + ": hit unexpected failure");
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: commit after thread start");
        }

        writer.Commit();
        try
        {
            writer.Dispose();
        }
        catch (Exception t)
        {
            JavaSystem.Out.Println("exception during close:");
            t.PrintStackTrace(JavaSystem.Out);
            writer.Rollback();
        }

        // Confirm that when doc hits exception partway through tokenization, it's deleted:
        IndexReader r2 = DirectoryReader.Open(dir);
        int count = r2.GetDocFreq(new Term("content4", "aaa"));
        int count2 = r2.GetDocFreq(new Term("content4", "ddd"));
        AssertEquals(count, count2);
        r2.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomExceptionsThreads()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false);// disable workflow checking as we forcefully close() in exceptional cases.
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.RAMBufferSizeMB = 0.2;
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        IndexWriter writer = RandomIndexWriter.MockIndexWriter(Random(), dir, iwc, new TestPoint1(this).Apply);
        ((ConcurrentMergeScheduler)writer.Config.MergeScheduler).SetSuppressExceptions();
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
                Fail("thread " + threads[i].Name + ": hit unexpected failure");
            }

        writer.Commit();
        try
        {
            writer.Dispose();
        }
        catch (Exception t)
        {
            JavaSystem.Out.Println("exception during close:");
            t.PrintStackTrace(JavaSystem.Out);
            writer.Rollback();
        }

        // Confirm that when doc hits exception partway through tokenization, it's deleted:
        IndexReader r2 = DirectoryReader.Open(dir);
        int count = r2.GetDocFreq(new Term("content4", "aaa"));
        int count2 = r2.GetDocFreq(new Term("content4", "ddd"));
        AssertEquals(count, count2);
        r2.Dispose();
        dir.Dispose();
    }

    // LUCENE-1198
    private sealed class TestPoint2
    {
        internal bool doFail;
        public void Apply(string name)
        {
            if (doFail && name.Equals("DocumentsWriterPerThread addDocuments start"))
                throw new Exception("intentionally failing");
        }
    }

    private static readonly string CrashFailMessage = "I'm experiencing problems";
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
                throw new IOException(CrashFailMessage);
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
        Directory dir = NewDirectory();
        TestPoint2 testPoint = new TestPoint2();
        IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), testPoint.Apply);
        Document doc = new Document();
        doc.Add(NewTextField("field", "a field", Field.Store.Yes));
        w.AddDocument(doc);
        testPoint.doFail = true;
        ExpectThrows<Exception>(typeof(Exception), () =>
        {
            w.AddDocument(doc);
        });
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1208
    public virtual void TestExceptionJustBeforeFlush()
    {
        Directory dir = NewDirectory();
        AtomicBoolean doCrash = new AtomicBoolean();
        Analyzer analyzer = new AnonymousAnalyzer(Analyzer.PerFieldReuseStrategy, doCrash);
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 2;
        IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, iwc, new TestPoint1(this).Apply);
        Document doc = new Document();
        doc.Add(NewTextField("field", "a field", Field.Store.Yes));
        w.AddDocument(doc);
        Document crashDoc = new Document();
        crashDoc.Add(NewTextField("crash", "do it on token 4", Field.Store.Yes));
        doCrash.Set(true);
        ExpectThrows<IOException>(typeof(IOException), () =>
        {
            w.AddDocument(crashDoc);
        });
        w.AddDocument(doc);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            TokenStream stream = tokenizer;
            if (doCrash.Get())
            {
                stream = new CrashingFilter(fieldName, stream);
            }

            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly AtomicBoolean doCrash;
        public AnonymousAnalyzer(ReuseStrategy reuseStrategy, AtomicBoolean doCrash) : base(reuseStrategy)
        {
            this.doCrash = doCrash;
        }
    }

    private sealed class TestPoint3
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
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.MaxBufferedDocs = 2;
        conf.MergePolicy = NewLogMergePolicy();
        ConcurrentMergeScheduler cms = new ConcurrentMergeScheduler();
        cms.SetSuppressExceptions();
        conf.MergeScheduler = cms;
        ((LogMergePolicy)conf.MergePolicy).MergeFactor = 2;
        ((LogMergePolicy)conf.MergePolicy).TargetSearchConcurrency = 1;
        TestPoint3 testPoint = new TestPoint3();
        IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, conf, testPoint.Apply);
        testPoint.doFail = true;
        Document doc = new Document();
        doc.Add(NewTextField("field", "a field", Field.Store.Yes));
        for (int i = 0; i < 10; i++)
        {
            try
            {
                w.AddDocument(doc);
            }
            catch (Exception)
            {
                break;
            }
        }

        try
        {
            ((ConcurrentMergeScheduler)w.Config.MergeScheduler).Sync();
        }
        catch (InvalidOperationException)
        {
        }

        AssertTrue(testPoint.failed);
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-1072
    public virtual void TestExceptionFromTokenStream()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new AnonymousAnalyzer1(), NoMergePolicy.Instance);
        conf.MaxBufferedDocs = Math.Max(3, conf.MaxBufferedDocs);
        IndexWriter writer = new IndexWriter(dir, conf);
        Document brokenDoc = new Document();
        string contents = "aa bb cc dd ee ff gg hh ii jj kk";
        brokenDoc.Add(NewTextField("content", contents, Field.Store.No));
        ExpectThrows<Exception>(typeof(Exception), () =>
        {
            writer.AddDocument(brokenDoc);
        });
        // Make sure we can add another normal document
        Document doc = new Document();
        doc.Add(NewTextField("content", "aa bb cc dd", Field.Store.No));
        writer.AddDocument(doc);
        // Make sure we can add another normal document
        doc = new Document();
        doc.Add(NewTextField("content", "aa bb cc dd", Field.Store.No));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        Term t = new Term("content", "aa");
        AssertEquals(3, reader.GetDocFreq(t));
        // Make sure the doc that hit the exception was marked
        // as deleted:
        PostingsEnum tdocs = TestUtil.Docs(Random(), reader, t.Field, new BytesRef(t.Text), null, 0);
        IBits liveDocs = MultiBits.GetLiveDocs(reader);
        int count = 0;
        while (tdocs.NextDoc() != DocIdSetIterator.NoMoreDocs)
        {
            if (liveDocs == null || liveDocs[tdocs.DocID])
            {
                count++;
            }
        }

        AssertEquals(2, count);
        AssertEquals(reader.GetDocFreq(new Term("content", "gg")), 0);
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
                throw new IOException();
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
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Simple, true);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional
            // cases.
            return new TokenStreamComponents(tokenizer, new AnonymousTokenFilter(tokenizer));
        }
    }

    private class FailOnlyOnFlush : MockDirectoryWrapper.Failure
    {
        internal new bool doFail = false;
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
                    throw new IOException("now failing during flush");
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
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document doc = new Document();
        string contents = "aa bb cc dd ee ff gg hh ii jj kk";
        doc.Add(NewTextField("content", contents, Field.Store.No));
        bool hitError = false;
        writer.AddDocument(doc);
        ExpectThrows<IOException>(typeof(IOException), () =>
        {
            writer.AddDocument(doc);
        });
        // only one flush should fail:
        AssertFalse(hitError);
        hitError = true;
        AssertTrue(writer.IsDeleterClosed);
        AssertTrue(writer.IsClosed);
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    public virtual void TestDocumentsWriterExceptions()
    {
        Analyzer analyzer = new AnonymousAnalyzer2(Analyzer.PerFieldReuseStrategy);
        for (int i = 0; i < 2; i++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: cycle i=" + i);
            }

            Directory dir = NewDirectory();
            IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.MergePolicy = NewLogMergePolicy();
            IndexWriter writer = new IndexWriter(dir, iwc);
            // don't allow a sudden merge to clean up the deleted
            // doc below:
            LogMergePolicy lmp = (LogMergePolicy)writer.Config.MergePolicy;
            lmp.MergeFactor = Math.Max(lmp.MergeFactor, 5);
            Document doc = new Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            writer.AddDocument(doc);
            writer.AddDocument(doc);
            doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
            doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
            IndexWriter finalWriter = writer;
            Document finalDoc = doc;
            IOException ioe = ExpectThrows<IOException>(typeof(IOException), () => finalWriter.AddDocument(finalDoc));
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: hit expected exception");
                ioe.PrintStackTrace(JavaSystem.Out);
            }

            if (0 == i)
            {
                doc = new Document();
                doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                writer.AddDocument(doc);
                writer.AddDocument(doc);
            }

            writer.Dispose();
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: open reader");
            }

            IndexReader reader = DirectoryReader.Open(dir);
            if (i == 0)
            {
                int subexpected = 5;
                AssertEquals(subexpected, reader.GetDocFreq(new Term("contents", "here")));
                AssertEquals(subexpected, reader.MaxDoc);
                int subnumDel = 0;
                IBits liveDocs = MultiBits.GetLiveDocs(reader);
                AssertNotNull(liveDocs);
                StoredFields substoredFields = reader.GetStoredFields();
                TermVectors subtermVectors = reader.GetTermVectors();
                for (int j = 0; j < reader.MaxDoc; j++)
                {
                    if (!liveDocs[j])
                        subnumDel++;
                    else
                    {
                        substoredFields.GetDocument(j);
                        Fields? dummy = subtermVectors[j];
                    }
                }

                AssertEquals(1, subnumDel);
            }

            reader.Dispose();
            IndexWriterConfig iwc1 = NewIndexWriterConfig(analyzer);
            iwc1.MaxBufferedDocs = 10;
            writer = new IndexWriter(dir, iwc1);
            doc = new Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            for (int j = 0; j < 17; j++)
                writer.AddDocument(doc);
            writer.ForceMerge(1);
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
            int expected = 19 + (1 - i) * 2;
            AssertEquals(expected, reader.GetDocFreq(new Term("contents", "here")));
            AssertEquals(expected, reader.MaxDoc);
            int numDel = 0;
            AssertNull(MultiBits.GetLiveDocs(reader));
            StoredFields storedFields = reader.GetStoredFields();
            TermVectors termVectors = reader.GetTermVectors();
            for (int j = 0; j < reader.MaxDoc; j++)
            {
                storedFields.GetDocument(j);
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
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            return new TokenStreamComponents(tokenizer, new CrashingFilter(fieldName, tokenizer));
        }
    }

    public virtual void TestDocumentsWriterExceptionFailOneDoc()
    {
        Analyzer analyzer = new AnonymousAnalyzer3(Analyzer.PerFieldReuseStrategy);
        for (int i = 0; i < 10; i++)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.MaxBufferedDocs = -1;
            iwc.RAMBufferSizeMB = Random().NextBoolean() ? 0.00001 : int.MaxValue;
            iwc.MergePolicy = new AnonymousFilterMergePolicy(NoMergePolicy.Instance);
            using (Directory dir = NewDirectory())
            using (IndexWriter writer = new IndexWriter(dir, iwc))
            {
                Document doc = new Document();
                doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                writer.AddDocument(doc);
                doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
                doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
                ExpectThrows<IOException>(typeof(IOException), () =>
                {
                    writer.AddDocument(doc);
                });
                writer.Commit();
                using (IndexReader reader = DirectoryReader.Open(dir))
                {
                    AssertEquals(2, reader.GetDocFreq(new Term("contents", "here")));
                    AssertEquals(2, reader.MaxDoc);
                    AssertEquals(1, reader.NumDocs);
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
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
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
        Analyzer analyzer = new AnonymousAnalyzer4(Analyzer.PerFieldReuseStrategy);
        int NUM_THREAD = 3;
        int NUM_ITER = AtLeast(10);
        for (int i = 0; i < 2; i++)
        {
            Directory dir = NewDirectory();
            {
                IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
                iwc.MaxBufferedDocs = int.MaxValue;
                iwc.RAMBufferSizeMB = -1;
                iwc.MergePolicy = new AnonymousFilterMergePolicy1(NoMergePolicy.Instance);
                IndexWriter subwriter = new IndexWriter(dir, iwc);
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
            AssertEquals("i=" + i, expected, reader.GetDocFreq(new Term("contents", "here")));
            AssertEquals(expected, reader.MaxDoc);
            int numDel = 0;
            IBits liveDocs = MultiBits.GetLiveDocs(reader);
            AssertNotNull(liveDocs);
            StoredFields storedFields = reader.GetStoredFields();
            TermVectors termVectors = reader.GetTermVectors();
            for (int j = 0; j < reader.MaxDoc; j++)
            {
                if (!liveDocs[j])
                    numDel++;
                else
                {
                    storedFields.GetDocument(j);
                    Fields? dummy = termVectors[j];
                }
            }

            reader.Dispose();
            AssertEquals(NUM_THREAD * NUM_ITER, numDel);
            IndexWriterConfig iwc1 = NewIndexWriterConfig(analyzer);
            iwc1.MaxBufferedDocs = 10;
            IndexWriter writer = new IndexWriter(dir, iwc1);
            Document doc = new Document();
            doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
            for (int j = 0; j < 17; j++)
                writer.AddDocument(doc);
            writer.ForceMerge(1);
            writer.Dispose();
            reader = DirectoryReader.Open(dir);
            expected += 17 - NUM_THREAD * NUM_ITER;
            AssertEquals(expected, reader.GetDocFreq(new Term("contents", "here")));
            AssertEquals(expected, reader.MaxDoc);
            AssertNull(MultiBits.GetLiveDocs(reader));
            storedFields = reader.GetStoredFields();
            termVectors = reader.GetTermVectors();
            for (int j = 0; j < reader.MaxDoc; j++)
            {
                storedFields.GetDocument(j);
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
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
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
                for (int iter = 0; iter < NumIter; iter++)
                {
                    Document doc = new Document();
                    doc.Add(NewField("contents", "here are some contents", DocCopyIterator.custom5));
                    writer.AddDocument(doc);
                    writer.AddDocument(doc);
                    doc.Add(NewField("crash", "this should crash after 4 terms", DocCopyIterator.custom5));
                    doc.Add(NewField("other", "this will not get indexed", DocCopyIterator.custom5));
                    ExpectThrows<IOException>(typeof(IOException), () =>
                    {
                        writer.AddDocument(doc);
                    });
                    if (0 == finalI)
                    {
                        Document extraDoc = new Document();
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
                    JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": ERROR: hit unexpected exception");
                    t.PrintStackTrace(JavaSystem.Out);
                }

                Fail();
            }
        }

        private readonly int NumIter;
        private readonly IndexWriter writer;
        private readonly int finalI;
        public AnonymousThreadWrapper(int NUM_ITER, IndexWriter writer, int finalI)
        {
            this.NumIter = NUM_ITER;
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: now throw exc:");
                        new Exception().PrintStackTrace(JavaSystem.Out);
                    }

                    throw new IOException("now failing on purpose during sync");
                }
            }
        }
    }

    // TODO: these are also in TestIndexWriter... add a simple doc-writing method
    // like this to LuceneTestCase?
    private void AddDoc(IndexWriter writer)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        writer.AddDocument(doc);
    }

    // LUCENE-1044: test exception during sync
    public virtual void TestExceptionDuringSync()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        FailOnlyInSync failure = new FailOnlyInSync();
        dir.FailOn(failure);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        iwc.MergePolicy = NewLogMergePolicy(5);
        IndexWriter writer = new IndexWriter(dir, iwc);
        failure.SetDoFail();
        for (int i = 0; i < 23; i++)
        {
            AddDoc(writer);
            if ((i - 1) % 2 == 0)
            {
                ExpectThrows(typeof(IOException), () => writer.Commit());
            }
        }

        ((ConcurrentMergeScheduler)writer.Config.MergeScheduler).Sync();
        AssertTrue(failure.didFail);
        failure.ClearDoFail();
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(23, reader.NumDocs);
        reader.Dispose();
        dir.Dispose();
    }

    private class FailOnlyInCommit : MockDirectoryWrapper.Failure
    {
        internal bool failOnCommit, failOnDeleteFile, failOnSyncMetadata;
        private readonly bool dontFailDuringGlobalFieldMap;
        private readonly bool dontFailDuringSyncMetadata;
        internal static readonly string PrepareStage = "PrepareCommit";
        internal static readonly string FinishStage = "FinishCommit";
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
                    throw new IOException("now fail during delete");
                }
            }
        }
    }

    public virtual void TestExceptionsDuringCommit()
    {
        FailOnlyInCommit[] failures = new FailOnlyInCommit[]
        {
            new FailOnlyInCommit(false, true, FailOnlyInCommit.PrepareStage),
            new FailOnlyInCommit(true, false, FailOnlyInCommit.PrepareStage),
            new FailOnlyInCommit(true, true, FailOnlyInCommit.PrepareStage),
            new FailOnlyInCommit(false, true, FailOnlyInCommit.FinishStage)
        };
        foreach (FailOnlyInCommit failure in failures)
        {
            MockDirectoryWrapper dir = NewMockDirectory();
            dir.SetFailOnCreateOutput(false);
            int fileCount = dir.ListAll().Length;
            IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Document doc = new Document();
            doc.Add(NewTextField("field", "a field", Field.Store.Yes));
            w.AddDocument(doc);
            dir.FailOn(failure);
            ExpectThrows<Exception>(typeof(Exception), () =>
            {
                w.Dispose();
            });
            AssertTrue("failOnCommit=" + failure.failOnCommit + " failOnDeleteFile=" + failure.failOnDeleteFile + " failOnSyncMetadata=" + failure.failOnSyncMetadata + "", failure.failOnCommit && (failure.failOnDeleteFile || failure.failOnSyncMetadata));
            w.Rollback();
            string[] files = dir.ListAll();
            AssertTrue(files.Length == fileCount || (files.Length == fileCount + 1 && Arrays.AsList(files).Contains(IndexWriter.WriteLockName)));
            dir.Dispose();
        }
    }

    public virtual void TestForceMergeExceptions()
    {
        Directory startDir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.MaxBufferedDocs = 2;
        conf.MergePolicy = NewLogMergePolicy();
        ((LogMergePolicy)conf.MergePolicy).MergeFactor = 100;
        IndexWriter w = new IndexWriter(startDir, conf);
        for (int i = 0; i < 27; i++)
        {
            AddDoc(w);
        }

        w.Dispose();
        int iter = TestNightly ? 200 : 10;
        for (int i = 0; i < iter; i++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter " + i);
            }

            MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(startDir));
            conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.MergeScheduler = new ConcurrentMergeScheduler();
            ((ConcurrentMergeScheduler)conf.MergeScheduler).SetSuppressExceptions();
            w = new IndexWriter(dir, conf);
            dir.SetRandomIOExceptionRate(0.5);
            try
            {
                w.ForceMerge(1);
            }
            catch (InvalidOperationException)
            {
            }
            catch (IOException ioe)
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
            catch (InvalidOperationException)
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.InfoStream = new AnonymousInfoStream(thrown);
        IndexWriter writer = new IndexWriter(dir, iwc);
        ExpectThrows<OutOfMemoryException>(typeof(OutOfMemoryException), () =>
        {
            writer.Dispose();
        });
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.InfoStream = new AnonymousInfoStream1(thrown);
        IndexWriter writer = new IndexWriter(dir, iwc);
        writer.AddDocument(new Document());
        ExpectThrows<OutOfMemoryException>(typeof(OutOfMemoryException), () =>
        {
            writer.Commit();
        });
        try
        {
            writer.Dispose();
        }
        catch (ArgumentException)
        {
        }

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            writer.AddDocument(new Document());
        });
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
    private sealed class TestPoint4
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
        Directory dir = NewDirectory();
        TestPoint4 testPoint = new TestPoint4();
        IndexWriter w = RandomIndexWriter.MockIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())), testPoint.Apply);
        AddDoc(w);
        testPoint.doFail = true;
        ExpectThrows<Exception>(typeof(Exception), () =>
        {
            w.Rollback();
        });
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
        IndexWriter writer = null;
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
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
        IndexInput @in = dir.OpenInput(segmentsFileName, IOContext.Readonce);
        IndexOutput @out = dir.CreateOutput(IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", 1 + gen), NewIOContext(Random()));
        @out.CopyBytes(@in, @in.Length - 1);
        byte b = @in.ReadByte();
        @out.WriteByte((byte)(1 + b));
        @out.Dispose();
        @in.Dispose();
        ExpectThrows<CorruptIndexException>(typeof(CorruptIndexException), () =>
        {
            DirectoryReader.Open(dir);
        });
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
        IndexWriter writer = null;
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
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
        string fileNameOut = IndexFileNames.FileNameFromGeneration(IndexFileNames.Segments, "", 1 + gen);
        IndexInput @in = dir.OpenInput(fileNameIn, IOContext.Readonce);
        IndexOutput @out = dir.CreateOutput(fileNameOut, NewIOContext(Random()));
        long length = @in.Length;
        for (int i = 0; i < length - 1; i++)
        {
            @out.WriteByte(@in.ReadByte());
        }

        @in.Dispose();
        @out.Dispose();
        dir.DeleteFile(fileNameIn);
        ExpectThrows<Exception>(typeof(Exception), () =>
        {
            DirectoryReader.Open(dir);
        });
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
        IndexWriter writer = null;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        iwc.UseCompoundFile = true;
        writer = new IndexWriter(dir, iwc);
        // Force creation of CFS:
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = true;
        writer.Config.Codec.CompoundFormat.MaxCFSSegmentSizeMB = double.PositiveInfinity;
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
            AssertTrue(si.Info.UseCompoundFile);
            IList<string> victims = new List<string>(si.Info.GetFiles());
            Collections.Shuffle(victims, Random());
            dir.DeleteFile(victims[0]);
            corrupted = true;
            break;
        }

        AssertTrue("failed to find cfs file to remove: ", corrupted);
        ExpectThrows<Exception>(typeof(Exception), () =>
        {
            DirectoryReader.Open(dir);
        });
        dir.Dispose();
    }

    public virtual void TestTermVectorExceptions()
    {
        FailOnTermVectors[] failures = new FailOnTermVectors[]
        {
            new FailOnTermVectors(FailOnTermVectors.AfterInitStage),
            new FailOnTermVectors(FailOnTermVectors.InitStage)
        };
        int num = AtLeast(1);
        for (int j = 0; j < num; j++)
        {
            foreach (FailOnTermVectors failure in failures)
            {
                MockDirectoryWrapper dir = NewMockDirectory();
                IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
                dir.FailOn(failure);
                int numDocs = 10 + Random().NextInt(30);
                for (int i = 0; i < numDocs; i++)
                {
                    Document doc = new Document();
                    // random TV
                    Field field = NewTextField(Random(), "field", "a field", Field.Store.Yes);
                    doc.Add(field);
                    try
                    {
                        w.AddDocument(doc);
                        AssertFalse(field.FieldType.StoreTermVectors);
                    }
                    catch (Exception e)
                    {
                        AssertTrue(e.GetMessage().StartsWith(FailOnTermVectors.ExcMsg));
                        // This is an aborting exception, so writer is closed:
                        AssertTrue(w.IsDeleterClosed);
                        AssertTrue(w.IsClosed);
                        dir.Dispose();
                        goto continueIters;
                    }

                    if (Random().NextInt(20) == 0)
                    {
                        w.Commit();
                        TestUtil.CheckIndex(dir);
                    }
                }

                Document document = new Document();
                document.Add(new TextField("field", "a field", Field.Store.Yes));
                w.AddDocument(document);
                for (int i = 0; i < numDocs; i++)
                {
                    Document doc = new Document();
                    Field field = NewTextField(Random(), "field", "a field", Field.Store.Yes);
                    doc.Add(field);
                    // random TV
                    try
                    {
                        w.AddDocument(doc);
                        AssertFalse(field.FieldType.StoreTermVectors);
                    }
                    catch (Exception e)
                    {
                        AssertTrue(e.GetMessage().StartsWith(FailOnTermVectors.ExcMsg));
                    }

                    if (Random().NextInt(20) == 0)
                    {
                        w.Commit();
                        TestUtil.CheckIndex(dir);
                    }
                }

                document = new Document();
                document.Add(new TextField("field", "a field", Field.Store.Yes));
                w.AddDocument(document);
                w.Dispose();
                IndexReader reader = DirectoryReader.Open(dir);
                AssertTrue(reader.NumDocs > 0);
                SegmentInfos.ReadLatestCommit(dir);
                foreach (LeafReaderContext context in reader.Leaves)
                {
                    AssertFalse(context.Reader.FieldInfos.HasTermVectors);
                }

                reader.Dispose();
                dir.Dispose();
            }

        continueIters:;
        }
    }

    private class FailOnTermVectors : MockDirectoryWrapper.Failure
    {
        internal static readonly string InitStage = "InitTermVectorsWriter";
        internal static readonly string AfterInitStage = "FinishDocument";
        internal static readonly string ExcMsg = "FOTV";
        private readonly string stage;
        public FailOnTermVectors(string stage)
        {
            this.stage = stage;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContains(typeof(TermVectorsConsumer), stage))
            {
                throw new Exception(ExcMsg);
            }
        }
    }

    public virtual void TestAddDocsNonAbortingException()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs1 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs1; docCount++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "good content", Field.Store.No));
            w.AddDocument(doc);
        }

        IList<Document> docs = new List<Document>();
        for (int docCount = 0; docCount < 7; docCount++)
        {
            Document doc = new Document();
            docs.Add(doc);
            doc.Add(NewStringField("id", docCount + "", Field.Store.No));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.No));
            if (docCount == 4)
            {
                MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
                tokenizer.SetReader(new StringReader("crash me on the 4th token"));
                tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
                Field f = new Field("crash", new CrashingFilter("crash", tokenizer), TextField.TypeNotStored);
                doc.Add(f);
            }
        }

        IOException expected = ExpectThrows<IOException>(typeof(IOException), () =>
        {
            w.AddDocuments(docs);
        });
        AssertEquals(CrashFailMessage, expected.GetMessage());
        int numDocs2 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs2; docCount++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "good content", Field.Store.No));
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
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs1 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs1; docCount++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "good content", Field.Store.No));
            w.AddDocument(doc);
        }

        // Use addDocs (no exception) to get docs in the index:
        IList<Document> docs = new List<Document>();
        int numDocs2 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs2; docCount++)
        {
            Document doc = new Document();
            docs.Add(doc);
            doc.Add(NewStringField("subid", "subs", Field.Store.No));
            doc.Add(NewStringField("id", docCount + "", Field.Store.No));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.No));
        }

        w.AddDocuments(docs);
        int numDocs3 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs3; docCount++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "good content", Field.Store.No));
            w.AddDocument(doc);
        }

        docs.Clear();
        int limit = TestUtil.NextInt(Random(), 2, 25);
        int crashAt = Random().NextInt(limit);
        for (int docCount = 0; docCount < limit; docCount++)
        {
            Document doc = new Document();
            docs.Add(doc);
            doc.Add(NewStringField("id", docCount + "", Field.Store.No));
            doc.Add(NewTextField("content", "silly content " + docCount, Field.Store.No));
            if (docCount == crashAt)
            {
                MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
                tokenizer.SetReader(new StringReader("crash me on the 4th token"));
                tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
                Field f = new Field("crash", new CrashingFilter("crash", tokenizer), TextField.TypeNotStored);
                doc.Add(f);
            }
        }

        IOException expected = ExpectThrows<IOException>(typeof(IOException), () =>
        {
            w.UpdateDocuments(new Term("subid", "subs"), docs);
        });
        AssertEquals(CrashFailMessage, expected.GetMessage());
        int numDocs4 = Random().NextInt(25);
        for (int docCount = 0; docCount < numDocs4; docCount++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "good content", Field.Store.No));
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
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            // set to null value
            string value = null;
            doc.Add(new StoredField("foo", value));
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null string value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredFieldReuse()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        Field theField = new StoredField("foo", "hello", StoredField.Type);
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            // set to null value
            theField.SetStringValue(null);
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null byte[] value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesField()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        iw.AddDocument(doc);
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () =>
        {
            // set to null value
            byte[] v = null;
            Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null byte[] value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesFieldReuse()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        Field theField = new StoredField("foo", new BytesRef("hello").Bytes);
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () =>
        {
            // set to null value
            byte[] v = null;
            theField.SetBytesValue(v);
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null bytesref value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesRefField()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            // set to null value
            BytesRef v = null;
            Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null bytesref value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredBytesRefFieldReuse()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        Field theField = new StoredField("foo", new BytesRef("hello"));
        doc.Add(theField);
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            // set to null value
            BytesRef v = null;
            theField.SetBytesValue(v);
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test a null data input value doesn't abort the entire segment
    /// </summary>
    public virtual void TestNullStoredDataInputField()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), () =>
        {
            // set to null value
            StoredFieldDataInput v = null;
            Field theField = new StoredField("foo", v);
            doc.Add(theField);
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrazyPositionIncrementGap()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer5();
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer));
        // add good document
        Document doc = new Document();
        iw.AddDocument(doc);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            doc.Add(NewTextField("foo", "bar", Field.Store.No));
            doc.Add(NewTextField("foo", "bar", Field.Store.No));
            iw.AddDocument(doc);
        });
        AssertNull(iw.TragicException);
        iw.Dispose();
        // make sure we see our good doc
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.Keyword, false));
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

        public override IndexInput OpenInput(string name, IOContext context)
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
        Directory d = new MockDirectoryWrapper(Random(), uoe);
        IndexWriter iw = new IndexWriter(d, NewIndexWriterConfig());
        iw.AddDocument(new Document());
        iw.Dispose();
        uoe.doFail = true;
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () =>
        {
            new IndexWriter(d, NewIndexWriterConfig());
        });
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
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new StringField("foo", "bar", Field.Store.No));
        // add a document
        iw.AddDocument(doc);
        iw.Commit();
        DirectoryReader ir = DirectoryReader.Open(dir);
        AssertEquals(1, ir.NumDocs);
        ir.Dispose();
        iw.Dispose();
        // Open and close the index a few times
        for (int i = 0; i < 10; i++)
        {
            failure.SetDoFail();
            iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
            try
            {
                iw = new IndexWriter(dir, iwc);
            }
            catch (InvalidOperationException ex)
            {
                // This is fine: we tripped IW's assert that all files it's about to fsync do exist:
                AssertTrue(ex.GetMessage().Matches("file .* does not exist; files=\\[.*\\]"));
            }
            catch (CorruptIndexException)
            {
                // Exceptions are fine - we are running out of file handlers here
                continue;
            }
            catch (FileNotFoundException)
            {
                continue;
            }

            failure.ClearDoFail();
            iw.Dispose();
            ir = DirectoryReader.Open(dir);
            AssertEquals("lost document after iteration: " + i, 1, ir.NumDocs);
            ir.Dispose();
        }

        // Check if document is still there
        failure.ClearDoFail();
        ir = DirectoryReader.Open(dir);
        AssertEquals(1, ir.NumDocs);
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
        Directory dir = NewDirectory();
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig());
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.IndexOptions = IndexOptions.DocsAndFreqs;
        doc.Add(new Field("foo", new AnonymousTokenStream(), ft));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            iw.AddDocument(doc);
        });
        AssertTrue(expected.GetMessage().Contains("too many tokens"));
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        internal ICharTermAttribute termAtt;
        internal IPositionIncrementAttribute posIncAtt;
        internal long num = 0;

        public AnonymousTokenStream()
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (num == int.MaxValue + 1L)
            {
                return false;
            }

            ClearAttributes();
            if (num == 0)
            {
                posIncAtt.PositionIncrement = 1;
            }
            else
            {
                posIncAtt.PositionIncrement = 0;
            }

            termAtt.Append("a");
            num++;
            if (Verbose && num % 1000000 == 0)
            {
                JavaSystem.Out.Println("indexed: " + num);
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
        Directory dir = NewMockDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(null);
        iwc.InfoStream = evilInfoStream;
        // TODO: cutover to RandomIndexWriter.mockIndexWriter?
        IndexWriter iw = new AnonymousIndexWriter(dir, iwc);
        Document doc = new Document();
        for (int i = 0; i < 10; i++)
        {
            iw.AddDocument(doc);
        }

        iw.Commit();
        iw.AddDocument(doc);
        // pool readers
        DirectoryReader r = DirectoryReader.Open(iw);
        // sometimes sneak in a pending commit: we don't want to leak a file handle to that segments_N
        if (Random().NextBoolean())
        {
            iw.PrepareCommit();
        }

        Exception expected = ExpectThrows<Exception>(typeof(Exception), () =>
        {
            iw.Rollback();
        });
        AssertEquals("BOOM!", expected.GetMessage());
        r.Dispose();
        // even though we hit exception: we are closed, no locks or files held, index in good state
        AssertTrue(iw.IsClosed);
        dir.ObtainLock(IndexWriter.WriteLockName).Dispose();
        r = DirectoryReader.Open(dir);
        AssertEquals(10, r.MaxDoc);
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

    private sealed class AnonymousIndexWriter : IndexWriter
    {
        public AnonymousIndexWriter(Directory d, IndexWriterConfig conf) : base(d, conf)
        {
        }

        protected override bool IsEnableTestPoints => true;
    }

    public virtual void TestRandomExceptionDuringRollback()
    {
        // fail in random places on i/o
        int numIters = RandomMultiplier * 75;
        for (int iter = 0; iter < numIters; iter++)
        {
            MockDirectoryWrapper dir = NewMockDirectory();
            dir.FailOn(new AnonymousFailure1());
            IndexWriterConfig iwc = new IndexWriterConfig(null);
            IndexWriter iw = new IndexWriter(dir, iwc);
            Document doc = new Document();
            for (int i = 0; i < 10; i++)
            {
                iw.AddDocument(doc);
            }

            iw.Commit();
            iw.AddDocument(doc);
            // pool readers
            DirectoryReader r = DirectoryReader.Open(iw);
            // sometimes sneak in a pending commit: we don't want to leak a file handle to that segments_N
            if (Random().NextBoolean())
            {
                iw.PrepareCommit();
            }

            try
            {
                iw.Rollback();
            }
            catch (FakeIOException)
            {
            }

            r.Dispose();
            // even though we hit exception: we are closed, no locks or files held, index in good state
            AssertTrue(iw.IsClosed);
            dir.ObtainLock(IndexWriter.WriteLockName).Dispose();
            r = DirectoryReader.Open(dir);
            AssertEquals(10, r.MaxDoc);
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
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: now fail; thread=" + Thread.CurrentThread.GetName() + " exc:");
                    new Exception().PrintStackTrace(JavaSystem.Out);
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
        IndexWriterConfig iwc = NewIndexWriterConfig();
        MergePolicy mp = iwc.MergePolicy;
        if (mp is TieredMergePolicy tmp)
        {
            if (tmp.MaxMergedSegmentMB < 0.2)
            {
                tmp.MaxMergedSegmentMB = 0.2;
            }
        }

        MergeScheduler ms = iwc.MergeScheduler;
        if (ms is ConcurrentMergeScheduler)
        {
            ((ConcurrentMergeScheduler)ms).SetSuppressExceptions();
        }

        IndexWriter w = new IndexWriter(dir, iwc);
        while (true)
        {
            try
            {
                Document doc = new Document();
                doc.Add(NewStringField("field", "string", Field.Store.No));
                w.AddDocument(doc);
                if (Random().NextInt(10) == 7)
                {
                    // Flush new segment:
                    DirectoryReader.Open(w).Dispose();
                }
            }
            catch (ObjectDisposedException)
            {
                // OK: e.g. CMS hit the exc in BG thread and closed the writer
                break;
            }
            catch (FakeIOException)
            {
                // OK: e.g. SMS hit the exception
                break;
            }
            catch (InvalidOperationException)
            {
                // OK: Merge-on-refresh refuses to run because IndexWriter hit a tragedy
                break;
            }
        }

        AssertNotNull(w.TragicException);
        AssertFalse(w.IsOpen);
        AssertTrue(didFail.Get());
        if (ms is ConcurrentMergeScheduler)
        {
            // Sneaky: CMS's merge thread will be concurrently rolling back IW due
            // to the tragedy, with this main thread, so we have to wait here
            // to ensure the rollback has finished, else MDW still sees open files:
            ((ConcurrentMergeScheduler)ms).Sync();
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
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: now fail; thread=" + Thread.CurrentThread.GetName() + " exc:");
                    new Exception().PrintStackTrace(JavaSystem.Out);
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
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.InfoStream = stream;
            using (IndexWriter writer = new AnonymousIndexWriter1(dir, iwc))
            {
                Exception e = ExpectThrows(typeof(Exception), () => writer.Rollback());
                AssertEquals("boom", e.GetMessage());
                AssertEquals("has suppressed exceptions: " + Arrays.ToString(e.GetSuppressed()), 0, e.GetSuppressed().Length);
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

    private sealed class AnonymousIndexWriter1 : IndexWriter
    {
        public AnonymousIndexWriter1(Directory d, IndexWriterConfig conf) : base(d, conf)
        {
        }

        protected override bool IsEnableTestPoints => true;
    }

    public virtual void TestExceptionOnSyncMetadata()
    {
        using (MockDirectoryWrapper dir = NewMockDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.CommitOnClose = false;
            IndexWriter writer = new IndexWriter(dir, iwc);
            writer.Commit();
            AtomicBoolean maybeFailDelete = new AtomicBoolean(false);
            Func<bool> failDelete = () => Random().NextBoolean() && maybeFailDelete.Get();
            dir.FailOn(new AnonymousFailure3(failDelete));
            for (int i = 0; i < 5; i++)
            {
                Document doc = new Document();
                doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.No));
                doc.Add(new NumericDocValuesField("dv", i));
                doc.Add(new BinaryDocValuesField("dv2", new BytesRef(Convert.ToString(i))));
                doc.Add(new SortedDocValuesField("dv3", new BytesRef(Convert.ToString(i))));
                doc.Add(new SortedSetDocValuesField("dv4", new BytesRef(Convert.ToString(i))));
                doc.Add(new SortedSetDocValuesField("dv4", new BytesRef(Convert.ToString(i - 1))));
                doc.Add(new SortedNumericDocValuesField("dv5", i));
                doc.Add(new SortedNumericDocValuesField("dv5", i - 1));
                doc.Add(NewTextField("text1", TestUtil.RandomAnalysisString(Random(), 20, true), Field.Store.No));
                // ensure we store something
                doc.Add(new StoredField("stored1", "foo"));
                doc.Add(new StoredField("stored1", "bar"));
                // ensure we get some payloads
                doc.Add(NewTextField("text_payloads", TestUtil.RandomAnalysisString(Random(), 6, true), Field.Store.No));
                // ensure we get some vectors
                FieldType ft = new FieldType(TextField.TypeNotStored);
                ft.StoreTermVectors = true;
                doc.Add(NewField("text_vectors", TestUtil.RandomAnalysisString(Random(), 6, true), ft));
                doc.Add(new IntPoint("point", Random().NextInt()));
                doc.Add(new IntPoint("point2d", Random().NextInt(), Random().NextInt()));
                writer.AddDocument(new Document());
            }

            Exception expected = ExpectThrows(typeof(Exception), () =>
            {
                writer.Commit();
            });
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
            AssertTrue(writer.IsClosed);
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
            else if (failDelete() && CallStackContains(typeof(IndexWriter), "RollbackInternalNoCommit") && CallStackContains(typeof(IndexFileDeleter), "DeleteFiles"))
            {
                throw new Exception("bang");
            }
        }
    }

    public virtual void TestPerFieldFinishExceptionDoesNotCorruptStoredFields()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Similarity = new AnonymousBM25Similarity();
        IndexWriter w = new IndexWriter(dir, iwc);

        Document bad = new Document();
        bad.Add(new TextField("text", "hello world", Field.Store.No));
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
        Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer6(Analyzer.PerFieldReuseStrategy);
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.CommitOnClose = false;
        iwc.MaxBufferedDocs = 3;
        MergePolicy mp = iwc.MergePolicy;
        iwc.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.Instance, mp);
        IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, iwc, Random());
        Document newdoc = new Document();
        newdoc.Add(NewTextField("crash", "do it on token 4", Field.Store.No));
        newdoc.Add(new IntPoint("int", 42));
        ExpectThrows<IOException>(typeof(IOException), () => w.AddDocument(newdoc));
        DirectoryReader r = w.GetReader(false, false);
        LeafReader onlyReader = GetOnlyLeafReader(r);
        // we mark the failed doc as deleted
        AssertEquals(onlyReader.NumDeletedDocs, 1);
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
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            tokenizer.SetEnableChecks(false); // disable workflow checking as we forcefully close() in exceptional cases.
            TokenStream stream = new CrashingFilter(fieldName, tokenizer);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }
}
