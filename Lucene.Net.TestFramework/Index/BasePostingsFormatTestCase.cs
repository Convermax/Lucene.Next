using static Org.Apache.Lucene.Index.PostingsEnum;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BasePostingsFormatTestCase : BaseIndexFileFormatTestCase
{
    internal static RandomPostingsTester postingsTester;
    public static void CreatePostings()
    {
        postingsTester = new RandomPostingsTester(Random());
    }

    public static void AfterClass()
    {
        postingsTester = null;
    }

    public virtual void TestDocsOnly()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DOCS, false);
    }

    public virtual void TestDocsAndFreqs()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DOCS_AND_FREQS, false);
    }

    public virtual void TestDocsAndFreqsAndPositions()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DOCS_AND_FREQS_AND_POSITIONS, false);
    }

    public virtual void TestDocsAndFreqsAndPositionsAndPayloads()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DOCS_AND_FREQS_AND_POSITIONS, true);
    }

    public virtual void TestDocsAndFreqsAndPositionsAndOffsets()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, false);
    }

    public virtual void TestDocsAndFreqsAndPositionsAndOffsetsAndPayloads()
    {
        postingsTester.TestFull(GetCodec(), CreateTempDir("testPostingsFormat.testExact"), IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, true);
    }

    public virtual void TestRandom()
    {
        int iters = 5;
        for (int iter = 0; iter < iters; iter++)
        {
            System.IO.DirectoryInfo path = CreateTempDir("testPostingsFormat");
            Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(path);
            bool indexPayloads = Random().NextBoolean();
            // TODO test thread safety of buildIndex too
            FieldsProducer fieldsProducer = postingsTester.BuildIndex(GetCodec(), dir, IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, indexPayloads, false);
            postingsTester.TestFields(fieldsProducer);
            // NOTE: you can also test "weaker" index options than
            // you indexed with:
            postingsTester.TestTerms(fieldsProducer, EnumSet.AllOf(typeof(RandomPostingsTester.Option)), IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, false);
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
        System.IO.DirectoryInfo path = CreateTempDir("testPostingsEnumReuse");
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(path);
        FieldsProducer fieldsProducer = postingsTester.BuildIndex(GetCodec(), dir, IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, Random().NextBoolean(), true);
        Collections.Shuffle(postingsTester.allTerms, Random());
        RandomPostingsTester.FieldAndTerm fieldAndTerm = postingsTester.allTerms[0];
        Terms terms = fieldsProducer.Terms(fieldAndTerm.field);
        Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
        te.SeekExact(fieldAndTerm.term);
        CheckReuse(te, PostingsEnum.FREQS, PostingsEnum.ALL, false);
        if (IsPostingsEnumReuseImplemented())
        {
            CheckReuse(te, PostingsEnum.ALL, PostingsEnum.ALL, true);
        }

        fieldsProducer.Dispose();
        dir.Dispose();
    }

    protected static void CheckReuse(Org.Apache.Lucene.Index.TermsEnum termsEnum, int firstFlags, int secondFlags, bool shouldReuse)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("", "something", Field.Store.NO));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        AssertEquals(1, ar.GetFieldInfos().Count);
        Terms terms = ar.Terms("");
        AssertNotNull(terms);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum.Next());
        AssertEquals(termsEnum.Term(), new BytesRef("something"));
        AssertNull(termsEnum.Next());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyFieldAndEmptyTerm()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("", "", Field.Store.NO));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        AssertEquals(1, ar.GetFieldInfos().Count);
        Terms terms = ar.Terms("");
        AssertNotNull(terms);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum.Next());
        AssertEquals(termsEnum.Term(), new BytesRef(""));
        AssertNull(termsEnum.Next());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestDidntWantFreqsButAskedAnyway()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "value", Field.Store.NO));
        iw.AddDocument(doc);
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = ar.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("value")));
        PostingsEnum docsEnum = termsEnum.Postings(null, PostingsEnum.NONE);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(GetCodec());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("field", "value", Field.Store.NO));
        iw.AddDocument(doc);
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = ar.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("value")));
        PostingsEnum docsEnum = termsEnum.Postings(null, PostingsEnum.POSITIONS);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        doc.Add(NewStringField("ghostField", "something", Field.Store.NO));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        // delete the only term for the field
        iw.DeleteDocuments(new Term("ghostField", "something"));
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        // Ghost busting terms dict impls will have
        // fields.size() == 0; all others must be == 1:
        AssertTrue(ar.GetFieldInfos().Count() <= 1);
        Terms terms = ar.Terms("ghostField");
        if (terms != null)
        {
            Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            BytesRef term = termsEnum.Next();
            if (term != null)
            {
                PostingsEnum postingsEnum = termsEnum.Postings(null);
                AssertTrue(postingsEnum.NextDoc() == PostingsEnum.NO_MORE_DOCS);
            }
        }

        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // Test seek in disorder.
    public virtual void TestDisorder()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewTieredMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 10000; i++)
        {
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            document.Add(new StringField("id", i + "", Field.Store.NO));
            iw.AddDocument(document);
        }

        iw.Commit();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("id").GetEnumerator();
        for (int i = 0; i < 20000; i++)
        {
            int n = Random().NextInt(0, 10000);
            BytesRef target = new BytesRef(n + "");
            // seekExact.
            AssertTrue(termsEnum.SeekExact(target));
            AssertEquals(termsEnum.Term(), target);
            // seekCeil.
            AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(target));
            AssertEquals(termsEnum.Term(), target);
        }

        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    protected virtual void SubCheckBinarySearch(Org.Apache.Lucene.Index.TermsEnum termsEnum)
    {
    }

    public virtual void TestBinarySearchTermLeaf()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewTieredMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 100000; i <= 100400; i++)
        {
            // only add odd number
            if (i % 2 == 1)
            {
                Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
                document.Add(new StringField("id", i + "", Field.Store.NO));
                iw.AddDocument(document);
            }
        }

        iw.Commit();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("id").GetEnumerator();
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
                AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(target));
                AssertEquals(termsEnum.Term(), target);
                if (i <= 100397)
                {
                    AssertEquals(new BytesRef(i + 2 + ""), termsEnum.Next());
                }
            }
            else
            {
                AssertEquals(SeekStatus.NOT_FOUND, termsEnum.SeekCeil(target));
                AssertEquals(new BytesRef(i + 1 + ""), termsEnum.Term());
            }
        }

        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef(100400 + "")));
        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // tests that level 2 ghost fields still work
    public virtual void TestLevel2Ghosts()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetCodec(GetCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        document.Add(new StringField("id", "0", Field.Store.NO));
        document.Add(new StringField("suggest_field", "apples", Field.Store.NO));
        iw.AddDocument(document);
        // need another document so whole segment isn't deleted
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Commit();
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new StringField("id", "1", Field.Store.NO));
        document.Add(new StringField("suggest_field2", "apples", Field.Store.NO));
        iw.AddDocument(document);
        iw.Commit();
        iw.DeleteDocuments(new Term("id", "0"));
        // first force merge creates a level 1 ghost field
        iw.ForceMerge(1);
        // second force merge creates a level 2 ghost field, causing MultiFields to include
        // "suggest_field" in its iteration, yet a null Terms is returned (no documents have
        // this field anymore)
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        // Must be concurrent because thread(s) can be merging
        // while up to one thread flushes, and each of those
        // threads iterates over the map while the flushing
        // thread might be adding to it:
        Dictionary<string, TermFreqs> termFreqs = new ConcurrentDictionary();
        AtomicInt64 sumDocFreq = new AtomicInt64();
        AtomicInt64 sumTotalTermFreq = new AtomicInt64();
        iwc.SetCodec(new AnonymousFilterCodec(GetCodec().GetName(), GetCodec()));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        LineFileDocs docs = new LineFileDocs(Random());
        int bytesToIndex = AtLeast(100) * 1024;
        int bytesIndexed = 0;
        while (bytesIndexed < bytesToIndex)
        {
            Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
            Org.Apache.Lucene.Document.Document justBodyDoc = new Org.Apache.Lucene.Document.Document();
            justBodyDoc.Add(doc.GetField("body"));
            w.AddDocument(justBodyDoc);
            bytesIndexed += RamUsageTester.RamUsed(justBodyDoc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        Terms terms = MultiTerms.GetTerms(r, "body");
        AssertEquals(sumDocFreq.Get(), terms.GetSumDocFreq());
        AssertEquals(sumTotalTermFreq.Get(), terms.GetSumTotalTermFreq());
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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
                catch (NotSupportedException uoe)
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
            bool isMerge = state.context.Context() == IOContext.Context.MERGE;
            // We only use one thread for flushing
            // in this test:
            if (!(isMerge || Thread.CurrentThread() == mainThread))
                Debug.Fail("isMerge||Thread.CurrentThread()==mainThread");
            // We iterate the provided TermsEnum
            // twice, so we excercise this new freedom
            // with the inverted API; if
            // addOnSecondPass is true, we add up
            // term stats on the 2nd iteration:
            bool addOnSecondPass = Random().NextBoolean();
            // System.out.println("write isMerge=" + isMerge + " 2ndPass=" +
            // addOnSecondPass);
            // Gather our own stats:
            Terms terms = fields.Terms("body");
            if (!(terms != null))
                Debug.Fail("terms!=null");
            Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            PostingsEnum docs = null;
            while (termsEnum.Next() != null)
            {
                BytesRef term = termsEnum.Term();
                // TODO: also sometimes ask for payloads/offsets?
                bool noPositions = Random().NextBoolean();
                if (noPositions)
                {
                    docs = termsEnum.Postings(docs, PostingsEnum.FREQS);
                }
                else
                {
                    docs = termsEnum.Postings(null, PostingsEnum.POSITIONS);
                }

                int docFreq = 0;
                long totalTermFreq = 0;
                while (docs.NextDoc() != PostingsEnum.NO_MORE_DOCS)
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
                        TermFreqs tf = termFreqs[termString];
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
                        docs = termsEnum.Postings(docs, PostingsEnum.FREQS);
                    }
                    else
                    {
                        docs = termsEnum.Postings(null, PostingsEnum.POSITIONS);
                    }

                    int docFreq = 0;
                    long totalTermFreq = 0;
                    while (docs.NextDoc() != PostingsEnum.NO_MORE_DOCS)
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
                        if (!(tf != null))
                            Debug.Fail("tf!=null");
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
                Org.Apache.Lucene.Index.TermsEnum.SeekStatus status = termsEnum.SeekCeil(term);
                if (status == SeekStatus.NOT_FOUND)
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
        public AnonymousFieldsConsumer(FieldsConsumer fieldsConsumer, SegmentWriteState state)
        {
            this.fieldsConsumer = fieldsConsumer;
            this.state = state;
        }
    }

    private sealed class AnonymousPostingsFormat : PostingsFormat
    {
        public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
        {
            FieldsConsumer fieldsConsumer = defaultPostingsFormat.FieldsConsumer(state);
            return new AnonymousFieldsConsumer(fieldsConsumer, state);
        }

        public override FieldsProducer FieldsProducer(SegmentReadState state)
        {
            return defaultPostingsFormat.FieldsProducer(state);
        }

        private readonly string name;
        private readonly PostingsFormat defaultPostingsFormat;
        public AnonymousPostingsFormat(string name, PostingsFormat defaultPostingsFormat) : base(name)
        {
            this.defaultPostingsFormat = defaultPostingsFormat;
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public override PostingsFormat PostingsFormat()
        {
            PostingsFormat defaultPostingsFormat = @delegate.PostingsFormat();
            ThreadWrapper mainThread = Thread.CurrentThread();
            return new AnonymousPostingsFormat(defaultPostingsFormat.GetName(), defaultPostingsFormat);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // asking for any flags: ok
        foreach (int flag in new int[]
        {
            NONE,
            FREQS,
            POSITIONS,
            PAYLOADS,
            OFFSETS,
            ALL
        }

        )
        {
            postings = termsEnum.Postings(null, flag);
            AssertEquals(-1, postings.DocID());
            AssertEquals(0, postings.NextDoc());
            AssertEquals(1, postings.Freq());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
            // reuse that too
            postings2 = termsEnum.Postings(postings, flag);
            AssertNotNull(postings2);
            AssertReused("foo", postings, postings2);
            // and it had better work
            AssertEquals(-1, postings2.DocID());
            AssertEquals(0, postings2.NextDoc());
            AssertEquals(1, postings2.Freq());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        }

        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPostingsEnumFreqs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for any flags: ok
        foreach (int flag in new int[]
        {
            NONE,
            FREQS,
            POSITIONS,
            PAYLOADS,
            OFFSETS,
            ALL
        }

        )
        {
            postings = termsEnum.Postings(null, flag);
            AssertEquals(-1, postings.DocID());
            AssertEquals(0, postings.NextDoc());
            if (flag != NONE)
            {
                AssertEquals(2, postings.Freq());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
            // reuse that too
            postings2 = termsEnum.Postings(postings, flag);
            AssertNotNull(postings2);
            AssertReused("foo", postings, postings2);
            // and it had better work
            AssertEquals(-1, postings2.DocID());
            AssertEquals(0, postings2.NextDoc());
            if (flag != NONE)
            {
                AssertEquals(2, postings2.Freq());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        }

        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer1());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("foo", "bar bar", Field.Store.NO));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads, offsets, etc don't cause an error if they aren't there
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumOffsets()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer2());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads don't cause an error if they aren't there
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumPayloads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Token token1 = new Token("bar", 0, 3);
        token1.SetPayload(new BytesRef("pay1"));
        Token token2 = new Token("bar", 4, 7);
        token2.SetPayload(new BytesRef("pay2"));
        doc.Add(new TextField("foo", new CannedTokenStream(token1, token2)));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPostingsEnumAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Token token1 = new Token("bar", 0, 3);
        token1.SetPayload(new BytesRef("pay1"));
        Token token2 = new Token("bar", 4, 7);
        token2.SetPayload(new BytesRef("pay2"));
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", new CannedTokenStream(token1, token2), ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        // sugar method (FREQS)
        PostingsEnum postings = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"));
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        Org.Apache.Lucene.Index.TermsEnum termsEnum = GetOnlyLeafReader(reader).Terms("foo").GetEnumerator();
        termsEnum.SeekExact(new BytesRef("bar"));
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        AssertReused("foo", postings, postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        AssertReused("foo", docsOnly, docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = GetOnlyLeafReader(reader).Postings(new Term("foo", "bar"), PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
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
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document doc)
    {
        foreach (IndexOptions opts in IndexOptions.Values())
        {
            if (opts == IndexOptions.NONE)
            {
                continue;
            }

            FieldType ft = new FieldType();
            ft.SetIndexOptions(opts);
            ft.Freeze();
            int numFields = Random().NextInt(5);
            for (int j = 0; j < numFields; ++j)
            {
                doc.Add(new Org.Apache.Lucene.Document.Field("f_" + opts, TestUtil.RandomSimpleString(Random(), 2), ft));
            }
        }
    }

    /// <summary>
    /// Test realistic data, which is often better at uncovering real bugs.
    /// </summary>
    public virtual void TestLineFileDocs()
    {
        // Use a FS dir and a non-randomized IWC to not slow down indexing
        using (Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir()))
        {
            using (LineFileDocs docs = new LineFileDocs(Random()))
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                int numDocs = AtLeast(10000);
                for (int i = 0; i < numDocs; ++i)
                {
                    // Only keep the body field, and don't index term vectors on it, we only care about
                    // postings
                    Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
                    IndexableField body = doc.GetField("body");
                    AssertNotNull(body);
                    AssertNotNull(body.StringValue());
                    AssertNotEquals(IndexOptions.NONE, body.FieldType().IndexOptions());
                    body = new TextField("body", body.StringValue(), Store.NO);
                    w.AddDocument(Collections.SingletonList(body));
                }

                w.ForceMerge(1);
            }

            TestUtil.CheckIndex(dir);
        }
    }

    public virtual void TestMismatchedFields()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f", "a", Store.NO));
        doc.Add(new StringField("g", "b", Store.NO));
        w1.AddDocument(doc);
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler()));
        w2.AddDocument(doc);
        w2.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w1);
        w1.Dispose();
        w2.AddIndexes(new MismatchedCodecReader((CodecReader)(GetOnlyLeafReader(reader)), Random()));
        reader.Dispose();
        w2.ForceMerge(1);
        reader = DirectoryReader.Open(w2);
        w2.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        Org.Apache.Lucene.Index.TermsEnum te = leafReader.Terms("f").GetEnumerator();
        AssertEquals("a", te.Next().Utf8ToString());
        AssertEquals(2, te.DocFreq());
        AssertNull(te.Next());
        te = leafReader.Terms("g").GetEnumerator();
        AssertEquals("b", te.Next().Utf8ToString());
        AssertEquals(2, te.DocFreq());
        AssertNull(te.Next());
        IOUtils.Dispose(reader, w2, dir1, dir2);
    }
}
