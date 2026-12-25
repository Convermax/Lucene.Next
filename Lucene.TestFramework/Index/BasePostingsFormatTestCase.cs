using System.Collections.Concurrent;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using Xunit;
using static Lucene.Index.PostingsEnum;
using static Lucene.Index.TermsEnum;

namespace Lucene.Tests.Index;

public abstract class BasePostingsFormatTestCase : BaseIndexFileFormatTestCase, IDisposable
{
    internal static RandomPostingsTester postingsTester;
    public BasePostingsFormatTestCase(ITestOutputHelper? helper = default) : base(helper)
    {
        postingsTester = new RandomPostingsTester(Random());
    }

    public override void Dispose()
    {
        base.Dispose();
        postingsTester = null;
    }

    public virtual void TestDocsOnly()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.Docs, false);
    }

    public virtual void TestDocsAndFreqs()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DocsAndFreqs, false);
    }

    public virtual void TestDocsAndFreqsAndPositions()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DocsAndFreqsAndPositions, false);
    }

    public virtual void TestDocsAndFreqsAndPositionsAndPayloads()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DocsAndFreqsAndPositions, true);
    }

    public virtual void TestDocsAndFreqsAndPositionsAndOffsets()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DocsAndFreqsAndPositionsAndOffsets, false);
    }

    public virtual void TestDocsAndFreqsAndPositionsAndOffsetsAndPayloads()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DocsAndFreqsAndPositionsAndOffsets, true);
    }

    public virtual void TestRandom()
    {
        int iters = 5;
        for (int iter = 0; iter < iters; iter++)
        {
            FileSystemInfo path = CreateTempDir("testPostingsFormat");
            Directory dir = NewFSDirectory(path);
            bool indexPayloads = Random().NextBoolean();
            // TODO test thread safety of buildIndex too
            FieldsProducer fieldsProducer = postingsTester.BuildIndex(GetCodec(), dir, IndexOptions.DocsAndFreqsAndPositionsAndOffsets, indexPayloads, false);
            postingsTester.TestFields(fieldsProducer);
            // NOTE: you can also test "weaker" index options than
            // you indexed with:
            postingsTester.TestTerms(fieldsProducer, EnumSet<RandomPostingsTester.Option>.AllOf(typeof(RandomPostingsTester.Option)), IndexOptions.DocsAndFreqsAndPositionsAndOffsets, IndexOptions.DocsAndFreqsAndPositionsAndOffsets, false);
            fieldsProducer.Dispose();
            fieldsProducer = null;
            dir.Dispose();
        }
    }

    protected virtual bool IsPostingsEnumReuseImplemented()
    {
        return true;
    }

    public virtual void TestPostingsEnumReuse()
    {
        FileSystemInfo path = CreateTempDir("testPostingsEnumReuse");
        Directory dir = NewFSDirectory(path);
        FieldsProducer fieldsProducer = postingsTester.BuildIndex(GetCodec(), dir, IndexOptions.DocsAndFreqsAndPositionsAndOffsets, Random().NextBoolean(), true);
        Collections.Shuffle(postingsTester.allTerms, Random());
        RandomPostingsTester.FieldAndTerm fieldAndTerm = postingsTester.allTerms[0];
        Terms terms = fieldsProducer.Terms(fieldAndTerm.field);
        TermsEnum te = terms.GetEnumerator();
        te.SeekExact(fieldAndTerm.term);
        CheckReuse(te, PostingsEnum.Freqs, PostingsEnum.All, false);
        if (IsPostingsEnumReuseImplemented())
        {
            CheckReuse(te, PostingsEnum.All, PostingsEnum.All, true);
        }

        fieldsProducer.Dispose();
        dir.Dispose();
    }

    protected static void CheckReuse(TermsEnum termsEnum, int firstFlags, int secondFlags, bool shouldReuse)
    {
        PostingsEnum postings1 = termsEnum.Postings(null, firstFlags);
        PostingsEnum postings2 = termsEnum.Postings(postings1, secondFlags);
        if (shouldReuse)
        {
            AssertSame("Expected PostingsEnum " + postings1.GetType().GetName() + " to be reused", postings1, postings2);
        }
        else
        {
            AssertNotSame("Expected PostingsEnum " + postings1.GetType().GetName() + " to not be reused", postings1, postings2);
        }
    }

    public virtual void TestJustEmptyField()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(NewStringField("", "something", Field.Store.No));
        iw.AddDocument(doc);
        DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        AssertEquals(1, ar.GetFieldInfos().Size());
        Terms terms = ar.Terms("");
        AssertNotNull(terms);
        TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum.Next());
        AssertEquals(termsEnum.Term(), new BytesRef("something"));
        AssertNull(termsEnum.Next());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyFieldAndEmptyTerm()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(NewStringField("", "", Field.Store.No));
        iw.AddDocument(doc);
        DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        AssertEquals(1, ar.GetFieldInfos().Size());
        Terms terms = ar.Terms("");
        AssertNotNull(terms);
        TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum.Next());
        AssertEquals(termsEnum.Term(), new BytesRef(""));
        AssertNull(termsEnum.Next());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestDidntWantFreqsButAskedAnyway()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("field", "value", Field.Store.No));
        iw.AddDocument(doc);
        iw.AddDocument(doc);
        DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        TermsEnum termsEnum = ar.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("value")));
        PostingsEnum docsEnum = termsEnum.Postings(null, PostingsEnum.None);
        AssertEquals(0, docsEnum.NextDoc());
        AssertEquals(1, docsEnum.Freq());
        AssertEquals(1, docsEnum.NextDoc());
        AssertEquals(1, docsEnum.Freq());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestAskForPositionsWhenNotThere()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(NewStringField("field", "value", Field.Store.No));
        iw.AddDocument(doc);
        iw.AddDocument(doc);
        DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        TermsEnum termsEnum = ar.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("value")));
        PostingsEnum docsEnum = termsEnum.Postings(null, PostingsEnum.Positions);
        AssertEquals(0, docsEnum.NextDoc());
        AssertEquals(1, docsEnum.Freq());
        AssertEquals(1, docsEnum.NextDoc());
        AssertEquals(1, docsEnum.Freq());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // tests that ghost fields still work
    // TODO: can this be improved?
    public virtual void TestGhosts()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        iw.AddDocument(doc);
        doc.Add(NewStringField("ghostField", "something", Field.Store.No));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        // delete the only term for the field
        iw.DeleteDocuments(new Term("ghostField", "something"));
        iw.ForceMerge(1);
        DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        // Ghost busting terms dict impls will have
        // fields.size() == 0; all others must be == 1:
        AssertTrue(ar.GetFieldInfos().Count() <= 1);
        Terms terms = ar.Terms("ghostField");
        if (terms != null)
        {
            TermsEnum termsEnum = terms.GetEnumerator();
            BytesRef term = termsEnum.Next();
            if (term != null)
            {
                PostingsEnum postingsEnum = termsEnum.Postings(null);
                AssertTrue(postingsEnum.NextDoc() == PostingsEnum.NoMoreDocs);
            }
        }

        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // Test seek in disorder.
    public virtual void TestDisorder()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewTieredMergePolicy());
        IndexWriter iw = new IndexWriter(dir, iwc);
        for (int i = 0; i < 1000; i++)
        {
            Document document = new Document();
            document.Add(new StringField("id", i + "", Field.Store.No));
            iw.AddDocument(document);
        }

        iw.Commit();
        iw.ForceMerge(1);
        DirectoryReader reader = DirectoryReader.Open(iw);
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("id").GetEnumerator();
        for (int i = 0; i < 2000; i++)
        {
            int n = Random().NextInt(0, 1000);
            BytesRef target = new BytesRef(n + "");
            // seekExact.
            AssertTrue(termsEnum.SeekExact(target));
            AssertEquals(termsEnum.Term(), target);
            // seekCeil.
            AssertEquals(SeekStatus.Found, termsEnum.SeekCeil(target));
            AssertEquals(termsEnum.Term(), target);
        }

        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    protected virtual void SubCheckBinarySearch(TermsEnum termsEnum)
    {
    }

    public virtual void TestBinarySearchTermLeaf()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewTieredMergePolicy());
        IndexWriter iw = new IndexWriter(dir, iwc);
        for (int i = 100000; i <= 100400; i++)
        {
            // only add odd number
            if (i % 2 == 1)
            {
                Document document = new Document();
                document.Add(new StringField("id", i + "", Field.Store.No));
                iw.AddDocument(document);
            }
        }

        iw.Commit();
        iw.ForceMerge(1);
        DirectoryReader reader = DirectoryReader.Open(iw);
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("id").GetEnumerator();
        // test seekExact
        for (int i = 100000; i <= 100400; i++)
        {
            BytesRef target = new BytesRef(i + "");
            if (i % 2 == 1)
            {
                AssertTrue(termsEnum.SeekExact(target));
                AssertEquals(termsEnum.Term(), target);
            }
            else
            {
                AssertFalse(termsEnum.SeekExact(target));
            }
        }

        SubCheckBinarySearch(termsEnum);
        // test seekCeil
        for (int i = 100000; i < 100400; i++)
        {
            BytesRef target = new BytesRef(i + "");
            if (i % 2 == 1)
            {
                AssertEquals(SeekStatus.Found, termsEnum.SeekCeil(target));
                AssertEquals(termsEnum.Term(), target);
                if (i <= 100397)
                {
                    AssertEquals(new BytesRef(i + 2 + ""), termsEnum.Next());
                }
            }
            else
            {
                AssertEquals(SeekStatus.NotFound, termsEnum.SeekCeil(target));
                AssertEquals(new BytesRef(i + 1 + ""), termsEnum.Term());
            }
        }

        AssertEquals(SeekStatus.End, termsEnum.SeekCeil(new BytesRef(100400 + "")));
        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // tests that level 2 ghost fields still work
    public virtual void TestLevel2Ghosts()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document document = new Document();
        document.Add(new StringField("id", "0", Field.Store.No));
        document.Add(new StringField("suggest_field", "apples", Field.Store.No));
        iw.AddDocument(document);
        // need another document so whole segment isn't deleted
        iw.AddDocument(new Document());
        iw.Commit();
        document = new Document();
        document.Add(new StringField("id", "1", Field.Store.No));
        document.Add(new StringField("suggest_field2", "apples", Field.Store.No));
        iw.AddDocument(document);
        iw.Commit();
        iw.DeleteDocuments(new Term("id", "0"));
        // first force merge creates a level 1 ghost field
        iw.ForceMerge(1);
        // second force merge creates a level 2 ghost field, causing MultiFields to include
        // "suggest_field" in its iteration, yet a null Terms is returned (no documents have
        // this field anymore)
        iw.AddDocument(new Document());
        iw.ForceMerge(1);
        DirectoryReader reader = DirectoryReader.Open(iw);
        IndexSearcher indexSearcher = new IndexSearcher(reader);
        AssertEquals(1, indexSearcher.Count(new TermQuery(new Term("id", "1"))));
        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private class TermFreqs
    {
        internal long totalTermFreq;
        internal int docFreq;
    }

    // LUCENE-5123: make sure we can visit postings twice
    // during flush/merge
    public virtual void TestInvertedWrite()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MaxTermLength));
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        // Must be concurrent because thread(s) can be merging
        // while up to one thread flushes, and each of those
        // threads iterates over the map while the flushing
        // thread might be adding to it:
        IDictionary<string, TermFreqs> termFreqs = new ConcurrentDictionary<string, TermFreqs>();
        AtomicInt64 sumDocFreq = new AtomicInt64();
        AtomicInt64 sumTotalTermFreq = new AtomicInt64();
        iwc.SetCodec(new AnonymousFilterCodec(GetCodec().GetName(), GetCodec(), termFreqs, sumDocFreq, sumTotalTermFreq));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        LineFileDocs docs = new LineFileDocs(Random());
        int bytesToIndex = AtLeast(100) * 1024;
        int bytesIndexed = 0;
        while (bytesIndexed < bytesToIndex)
        {
            Document doc = docs.NextDoc();
            Document justBodyDoc = new Document();
            justBodyDoc.Add(doc.GetField("body"));
            w.AddDocument(justBodyDoc);
            bytesIndexed += (int)RamUsageTester.RamUsed(justBodyDoc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        Terms terms = MultiTerms.GetTerms(r, "body");
        AssertEquals(sumDocFreq.Get(), terms.GetSumDocFreq());
        AssertEquals(sumTotalTermFreq.Get(), terms.GetSumTotalTermFreq());
        TermsEnum termsEnum = terms.GetEnumerator();
        long termCount = 0;
        bool supportsOrds = true;
        while (termsEnum.Next() != null)
        {
            BytesRef term = termsEnum.Term();
            AssertEquals(termFreqs[term.Utf8ToString()].docFreq, termsEnum.DocFreq());
            AssertEquals(termFreqs[term.Utf8ToString()].totalTermFreq, termsEnum.TotalTermFreq());
            if (supportsOrds)
            {
                long ord;
                try
                {
                    ord = termsEnum.Ord();
                }
                catch (NotSupportedException)
                {
                    supportsOrds = false;
                    ord = -1;
                }

                if (ord != -1)
                {
                    AssertEquals(termCount, ord);
                }
            }

            termCount++;
        }

        AssertEquals(termFreqs.Count, termCount);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFieldsConsumer : FieldsConsumer
    {
        public override void Write(Fields fields, NormsProducer norms)
        {
            fieldsConsumer.Write(fields, norms);
            bool isMerge = state.context.DoContext() == UsageContext.Merge;
            // We only use one thread for flushing
            // in this test:
            if (Asserts.Enabled && !(isMerge || Thread.CurrentThread == mainThread))
                throw new InvalidOperationException("isMerge||Thread.CurrentThread==mainThread");
            // We iterate the provided TermsEnum
            // twice, so we exercise this new freedom
            // with the inverted API; if
            // addOnSecondPass is true, we add up
            // term stats on the 2nd iteration:
            bool addOnSecondPass = Random().NextBoolean();
            // System.out.println("write isMerge=" + isMerge + " 2ndPass=" +
            // addOnSecondPass);
            // Gather our own stats:
            Terms terms = fields.Terms("body");
            if (Asserts.Enabled && !(terms != null))
                throw new InvalidOperationException("terms!=null");
            TermsEnum termsEnum = terms.GetEnumerator();
            PostingsEnum docs = null;
            while (termsEnum.Next() != null)
            {
                BytesRef term = termsEnum.Term();
                // TODO: also sometimes ask for payloads/offsets?
                bool noPositions = Random().NextBoolean();
                if (noPositions)
                {
                    docs = termsEnum.Postings(docs, PostingsEnum.Freqs);
                }
                else
                {
                    docs = termsEnum.Postings(null, PostingsEnum.Positions);
                }

                int docFreq = 0;
                long totalTermFreq = 0;
                while (docs.NextDoc() != PostingsEnum.NoMoreDocs)
                {
                    docFreq++;
                    totalTermFreq += docs.Freq();
                    int limit = TestUtil.NextInt(Random(), 1, docs.Freq());
                    if (!noPositions)
                    {
                        for (int i = 0; i < limit; i++)
                        {
                            docs.NextPosition();
                        }
                    }
                }

                string termString = term.Utf8ToString();
                // During merge we should only see terms
                // we had already seen during a
                // previous flush:
                AssertTrue(isMerge == false || termFreqs.ContainsKey(termString));
                if (isMerge == false)
                {
                    if (addOnSecondPass == false)
                    {
                        TermFreqs? tf = termFreqs.GetValueOrDefaultNullable(termString);
                        if (tf == null)
                        {
                            tf = new TermFreqs();
                            termFreqs.Put(termString, tf);
                        }

                        tf.docFreq += docFreq;
                        tf.totalTermFreq += totalTermFreq;
                        sumDocFreq.AddAndGet(docFreq);
                        sumTotalTermFreq.AddAndGet(totalTermFreq);
                    }
                    else if (termFreqs.ContainsKey(termString) == false)
                    {
                        // Add placeholder (2nd pass will
                        // set its counts):
                        termFreqs.Put(termString, new TermFreqs());
                    }
                }
            }

            // Also test seeking the TermsEnum:
            foreach (string term in termFreqs.KeySet())
            {
                if (termsEnum.SeekExact(new BytesRef(term)))
                {
                    // TODO: also sometimes ask for payloads/offsets?
                    bool noPositions = Random().NextBoolean();
                    if (noPositions)
                    {
                        docs = termsEnum.Postings(docs, PostingsEnum.Freqs);
                    }
                    else
                    {
                        docs = termsEnum.Postings(null, PostingsEnum.Positions);
                    }

                    int docFreq = 0;
                    long totalTermFreq = 0;
                    while (docs.NextDoc() != PostingsEnum.NoMoreDocs)
                    {
                        docFreq++;
                        totalTermFreq += docs.Freq();
                        int limit = TestUtil.NextInt(Random(), 1, docs.Freq());
                        if (!noPositions)
                        {
                            for (int i = 0; i < limit; i++)
                            {
                                docs.NextPosition();
                            }
                        }
                    }

                    if (isMerge == false && addOnSecondPass)
                    {
                        TermFreqs tf = termFreqs[term];
                        if (Asserts.Enabled && !(tf != null))
                            throw new InvalidOperationException("tf!=null");
                        tf.docFreq += docFreq;
                        tf.totalTermFreq += totalTermFreq;
                        sumDocFreq.AddAndGet(docFreq);
                        sumTotalTermFreq.AddAndGet(totalTermFreq);
                    }

                    // System.out.println("  term=" + term + " docFreq=" + docFreq + " ttDF=" +
                    // termToDocFreq.get(term));
                    AssertTrue(docFreq <= termFreqs[term].docFreq);
                    AssertTrue(totalTermFreq <= termFreqs[term].totalTermFreq);
                }
            }

            // Also test seekCeil
            for (int iter = 0; iter < 10; iter++)
            {
                BytesRef term = new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()));
                TermsEnum.SeekStatus status = termsEnum.SeekCeil(term);
                if (status == SeekStatus.NotFound)
                {
                    AssertTrue(term.CompareTo(termsEnum.Term()) < 0);
                }
            }
        }

        public override void Dispose()
        {
            fieldsConsumer.Dispose();
        }

        private readonly FieldsConsumer fieldsConsumer;
        private readonly SegmentWriteState state;
        private readonly IDictionary<string, TermFreqs> termFreqs;
        private readonly AtomicInt64 sumDocFreq;
        private readonly AtomicInt64 sumTotalTermFreq;
        private readonly ThreadWrapper mainThread;

        public AnonymousFieldsConsumer(FieldsConsumer fieldsConsumer, SegmentWriteState state, IDictionary<string, TermFreqs> termFreqs, AtomicInt64 sumDocFreq, AtomicInt64 sumTotalTermFreq, ThreadWrapper mainThread)
        {
            this.fieldsConsumer = fieldsConsumer;
            this.state = state;
            this.termFreqs = termFreqs;
            this.sumDocFreq = sumDocFreq;
            this.sumTotalTermFreq = sumTotalTermFreq;
            this.mainThread = mainThread;
        }
    }

    private sealed class AnonymousPostingsFormat : PostingsFormat
    {
        public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
        {
            FieldsConsumer fieldsConsumer = defaultPostingsFormat.FieldsConsumer(state);
            return new AnonymousFieldsConsumer(fieldsConsumer, state, termFreqs, sumDocFreq, sumTotalTermFreq, mainThread);
        }

        public override FieldsProducer FieldsProducer(SegmentReadState state)
        {
            return defaultPostingsFormat.FieldsProducer(state);
        }

        private readonly PostingsFormat defaultPostingsFormat;
        private readonly IDictionary<string, TermFreqs> termFreqs;
        private readonly AtomicInt64 sumDocFreq;
        private readonly AtomicInt64 sumTotalTermFreq;
        private readonly ThreadWrapper mainThread;

        public AnonymousPostingsFormat(string name, PostingsFormat defaultPostingsFormat, IDictionary<string, TermFreqs> termFreqs, AtomicInt64 sumDocFreq, AtomicInt64 sumTotalTermFreq, ThreadWrapper mainThread) : base(name)
        {
            this.defaultPostingsFormat = defaultPostingsFormat;
            this.termFreqs = termFreqs;
            this.sumDocFreq = sumDocFreq;
            this.sumTotalTermFreq = sumTotalTermFreq;
            this.mainThread = mainThread;
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        private IDictionary<string, TermFreqs> termFreqs;
        private AtomicInt64 sumDocFreq;
        private AtomicInt64 sumTotalTermFreq;

        public AnonymousFilterCodec(string name, Codec @delegate, IDictionary<string, TermFreqs> termFreqs, AtomicInt64 sumDocFreq, AtomicInt64 sumTotalTermFreq) : base(name, @delegate)
        {
            this.termFreqs = termFreqs;
            this.sumDocFreq = sumDocFreq;
            this.sumTotalTermFreq = sumTotalTermFreq;
        }

        public override PostingsFormat PostingsFormat()
        {
            PostingsFormat defaultPostingsFormat = @delegate.PostingsFormat();
            ThreadWrapper mainThread = Thread.CurrentThread;
            return new AnonymousPostingsFormat(defaultPostingsFormat.GetName(), defaultPostingsFormat, termFreqs, sumDocFreq, sumTotalTermFreq, mainThread);
        }
    }

    protected virtual void AssertReused(string field, PostingsEnum p1, PostingsEnum p2)
    {
        // if its not DirectPF, we should always reuse. This one has trouble.
        if (!"Direct".Equals(TestUtil.GetPostingsFormat(field)))
        {
            AssertSame(p1, p2);
        }
    }

    public virtual void TestPostingsEnumDocsOnly()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(null);
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new StringField("foo", "bar", Field.Store.No));
        iw.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // termsenum reuse (FREQS)
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // asking for any flags: ok
        foreach (int flag in new int[]
        {
            None,
            Freqs,
            Positions,
            Payloads,
            Offsets,
            All
        }

        )
        {
            postings = termsEnum.Postings(null, flag);
            AssertEquals(-1, postings.DocID());
            AssertEquals(0, postings.NextDoc());
            AssertEquals(1, postings.Freq());
            AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
            // reuse that too
            postings2 = termsEnum.Postings(postings, flag);
            AssertNotNull(postings2);
            AssertReused("foo", postings, postings2);
            // and it had better work
            AssertEquals(-1, postings2.DocID());
            AssertEquals(0, postings2.NextDoc());
            AssertEquals(1, postings2.Freq());
            AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        }

        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPostingsEnumFreqs()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new AnonymousAnalyzer());
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.SetIndexOptions(IndexOptions.DocsAndFreqs);
        doc.Add(new Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // termsenum reuse (FREQS)
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.None);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.None);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly2.NextDoc());
        // asking for any flags: ok
        foreach (int flag in new int[]
        {
            None,
            Freqs,
            Positions,
            Payloads,
            Offsets,
            All
        }

        )
        {
            postings = termsEnum.Postings(null, flag);
            AssertEquals(-1, postings.DocID());
            AssertEquals(0, postings.NextDoc());
            if (flag != None)
            {
                AssertEquals(2, postings.Freq());
            }

            AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
            // reuse that too
            postings2 = termsEnum.Postings(postings, flag);
            AssertNotNull(postings2);
            AssertReused("foo", postings, postings2);
            // and it had better work
            AssertEquals(-1, postings2.DocID());
            AssertEquals(0, postings2.NextDoc());
            if (flag != None)
            {
                AssertEquals(2, postings2.Freq());
            }

            AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        }

        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumPositions()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new AnonymousAnalyzer1());
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new TextField("foo", "bar bar", Field.Store.No));
        iw.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // termsenum reuse (FREQS)
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.None);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.None);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Positions);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Positions);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        // payloads, offsets, etc don't cause an error if they aren't there
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Payloads);
        AssertNotNull(docsAndPositionsEnum);
        // but make sure they work
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Payloads);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Offsets);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Offsets);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.All);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.All);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumOffsets()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new AnonymousAnalyzer2());
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.SetIndexOptions(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
        doc.Add(new Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // termsenum reuse (FREQS)
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.None);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.None);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Positions);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Positions);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        // payloads don't cause an error if they aren't there
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Payloads);
        AssertNotNull(docsAndPositionsEnum);
        // but make sure they work
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Payloads);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Offsets);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Offsets);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.All);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.All);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumPayloads()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(null);
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        Token token1 = new Token("bar", 0, 3);
        token1.SetPayload(new BytesRef("pay1"));
        Token token2 = new Token("bar", 4, 7);
        token2.SetPayload(new BytesRef("pay2"));
        doc.Add(new TextField("foo", new CannedTokenStream(token1, token2)));
        iw.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // termsenum reuse (FREQS)
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.None);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.None);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Positions);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Positions);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        // payloads
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Payloads);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Payloads);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Offsets);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Offsets);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.All);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.All);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPostingsEnumAll()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(null);
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        Token token1 = new Token("bar", 0, 3);
        token1.SetPayload(new BytesRef("pay1"));
        Token token2 = new Token("bar", 4, 7);
        token2.SetPayload(new BytesRef("pay2"));
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.SetIndexOptions(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
        doc.Add(new Field("foo", new CannedTokenStream(token1, token2), ft));
        iw.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings.NextDoc());
        // termsenum reuse (FREQS)
        TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NoMoreDocs, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.None);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.None);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Positions);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Positions);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        // payloads
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Payloads);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Payloads);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.Offsets);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.Offsets);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || new BytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.All);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.All);
        AssertReused("foo", docsAndPositionsEnum, docsAndPositionsEnum2);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertEquals(new BytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertEquals(new BytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NoMoreDocs, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    protected override void AddRandomFields(Document doc)
    {
        foreach (IndexOptions opts in Enum.GetValues<IndexOptions>())
        {
            if (opts == IndexOptions.None || opts == IndexOptions.DocsAndCustomFreqs)
            {
                continue;
            }

            FieldType ft = new FieldType();
            ft.SetIndexOptions(opts);
            ft.Freeze();
            int numFields = Random().NextInt(5);
            for (int j = 0; j < numFields; ++j)
            {
                doc.Add(new Field("f_" + opts.Name(), TestUtil.RandomSimpleString(Random(), 2), ft));
            }
        }
    }

    /// <summary>
    /// Test realistic data, which is often better at uncovering real bugs.
    /// </summary>
    [Nightly]
    public virtual void TestLineFileDocs()
    {
        // Use a FS dir and a non-randomized IWC to not slow down indexing
        using (Directory dir = NewFSDirectory(CreateTempDir()))
        {
            using (LineFileDocs docs = new LineFileDocs(Random()))
            using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig()))
            {
                int numDocs = AtLeast(10000);
                for (int i = 0; i < numDocs; ++i)
                {
                    // Only keep the body field, and don't index term vectors on it, we only care about
                    // postings
                    Document doc = docs.NextDoc();
                    IIndexableField body = doc.GetField("body");
                    AssertNotNull(body);
                    AssertNotNull(body.StringValue());
                    AssertNotEquals(IndexOptions.None, body.FieldType().IndexOptions);
                    body = new TextField("body", body.StringValue(), Field.Store.No);
                    w.AddDocument(Collections.SingletonList(body));
                }

                w.ForceMerge(1);
            }

            TestUtil.CheckIndex(dir);
        }
    }

    public virtual void TestMismatchedFields()
    {
        Directory dir1 = NewDirectory();
        IndexWriter w1 = new IndexWriter(dir1, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(new StringField("f", "a", Field.Store.No));
        doc.Add(new StringField("g", "b", Field.Store.No));
        w1.AddDocument(doc);
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler()));
        w2.AddDocument(doc);
        w2.Commit();
        DirectoryReader reader = DirectoryReader.Open(w1);
        w1.Dispose();
        w2.AddIndexes(new MismatchedCodecReader((CodecReader)GetOnlyLeafReader(reader), Random()));
        reader.Dispose();
        w2.ForceMerge(1);
        reader = DirectoryReader.Open(w2);
        w2.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        TermsEnum te = leafReader.Terms("f").GetEnumerator();
        AssertEquals("a", te.Next().Utf8ToString());
        AssertEquals(2, te.DocFreq());
        AssertNull(te.Next());
        te = leafReader.Terms("g").GetEnumerator();
        AssertEquals("b", te.Next().Utf8ToString());
        AssertEquals(2, te.DocFreq());
        AssertNull(te.Next());
        IOUtils.Dispose(reader, w2, dir1, dir2);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestDocIDRunEnd()
    {
        Directory dir = NewDirectory();
        for (int iter = 0; iter < 100; ++iter)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig().SetOpenMode(OpenMode.Create);
            iwc.SetCodec(GetCodec());
            // Prevent randomization from slowing down indexing too much
            if (iwc.GetMaxBufferedDocs() < 1000)
            {
                iwc.SetMaxBufferedDocs(1000);
            }

            IndexWriter iw = new IndexWriter(dir, iwc);
            Document emptyDoc = new Document();
            Document doc = new Document();
            doc.Add(new StringField("", "something", Field.Store.No));
            int numEmptyDocs = TestUtil.NextInt(Random(), 0, 5000);
            int numDocs = TestUtil.NextInt(Random(), 4096, 20000);
            for (int i = 0; i < numEmptyDocs; ++i)
            {
                iw.AddDocument(emptyDoc);
            }

            for (int i = 0; i < numDocs; ++i)
            {
                iw.AddDocument(doc);
            }

            iw.ForceMerge(1);
            DirectoryReader ir = DirectoryReader.Open(iw);
            LeafReader ar = GetOnlyLeafReader(ir);
            TestUtil.CheckReader(ar);
            ir.Dispose();
            iw.Dispose();
        }

        dir.Dispose();
    }
}
