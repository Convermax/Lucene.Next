using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[Monster("very slow, use 5g minimum heap")]
[TimeoutSuite(millis: 80 * TimeUnits.Hour)]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BTerms : LuceneTestCase
{
    private static readonly int TokenLen = 5;
    private static readonly BytesRef bytes = new BytesRef(TokenLen);
    private sealed class MyTokenStream : TokenStream
    {
        private readonly int tokensPerDoc;
        private int tokenCount;
        public readonly IList<BytesRef> savedTerms = new List<BytesRef>();
        private int nextSave;
        private long termCounter;
        private readonly Random random;
        public MyTokenStream(Random random, int tokensPerDoc) : base(new MyAttributeFactory(AttributeFactory.DefaultAttributeFactory))
        {
            this.tokensPerDoc = tokensPerDoc;
            AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
            bytes.Length = TokenLen;
            this.random = random;
            nextSave = TestUtil.NextInt(random, 500000, 1000000);
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            if (tokenCount >= tokensPerDoc)
            {
                return false;
            }

            int shift = 32;
            for (int i = 0; i < 5; i++)
            {
                bytes.Bytes[i] = (byte)((termCounter >> shift) & 0xFF);
                shift -= 8;
            }

            termCounter++;
            tokenCount++;
            if (--nextSave == 0)
            {
                savedTerms.Add(BytesRef.DeepCopyOf(bytes));
                JavaSystem.Out.Println("TEST: save term=" + bytes);
                nextSave = TestUtil.NextInt(random, 500000, 1000000);
            }

            return true;
        }

        public override void Reset()
        {
            tokenCount = 0;
        }

        private sealed class MyTermAttributeImpl : AttributeImpl, ITermToBytesRefAttribute
        {
            public BytesRef BytesRef => bytes;

            public override void Clear()
            {
            }

            public override void CopyTo(AttributeImpl target)
            {
                throw new NotSupportedException();
            }

            public override MyTermAttributeImpl Clone()
            {
                throw new NotSupportedException();
            }

            public override void ReflectWith(AttributeReflector reflector)
            {
                reflector(typeof(ITermToBytesRefAttribute), "bytes", BytesRef);
            }
        }

        private sealed class MyAttributeFactory : AttributeFactory
        {
            private readonly AttributeFactory @delegate;
            public MyAttributeFactory(AttributeFactory @delegate)
            {
                this.@delegate = @delegate;
            }

            public override AttributeImpl CreateAttributeInstance(Type attClass)
            {
                if (attClass == typeof(ITermToBytesRefAttribute))
                    return new MyTermAttributeImpl();
                if (typeof(ICharTermAttribute).IsAssignableFrom(attClass))
                    throw new ArgumentException("no");
                return @delegate.CreateAttributeInstance(attClass);
            }
        }
    }

    public virtual void DoTest2BTerms()
    {
        JavaSystem.Out.Println("Starting Test2B");
        long TERM_COUNT = ((long)int.MaxValue) + 100000000;
        int TERMS_PER_DOC = TestUtil.NextInt(Random(), 100000, 1000000);
        IList<BytesRef> savedTerms = null;
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BTerms"));
        // MockDirectoryWrapper dir = newFSDirectory(new File("/p/lucene/indices/2bindex"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        // don't double-checkindex
        dir.SetCheckIndexOnClose(false);
        if (true)
        {
            IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
            {
                MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
                RAMBufferSizeMB = 256.0,
                MergeScheduler = new ConcurrentMergeScheduler(),
                MergePolicy = NewLogMergePolicy(10),
                OpenMode = OpenMode.Create,
                Codec = TestUtil.GetDefaultCodec()
            });
            w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
            MergePolicy mp = w.Config.MergePolicy;
            if (mp is LogByteSizeMergePolicy)
            {
                // 1 petabyte:
                ((LogByteSizeMergePolicy)mp).MaxMergeMB = 1024 * 1024 * 1024;
            }

            Document doc = new Document();
            MyTokenStream ts = new MyTokenStream(Random(), TERMS_PER_DOC);
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.IndexOptions = IndexOptions.Docs;
            customType.OmitNorms = true;
            Field field = new Field("field", ts, customType);
            doc.Add(field);
            // w.setInfoStream(System.out);
            int numDocs = (int)(TERM_COUNT / TERMS_PER_DOC);
            JavaSystem.Out.Println("TERMS_PER_DOC=" + TERMS_PER_DOC);
            JavaSystem.Out.Println("numDocs=" + numDocs);
            for (int i = 0; i < numDocs; i++)
            {
                long t0 = JavaSystem.NanoTime();
                w.AddDocument(doc);
                JavaSystem.Out.Println(i + " of " + numDocs + " " + TimeUnit.Nanoseconds.ToMillis(JavaSystem.NanoTime() - t0) + " ms");
            }

            savedTerms = ts.savedTerms;
            JavaSystem.Out.Println("TEST: full merge");
            w.ForceMerge(1);
            JavaSystem.Out.Println("TEST: close writer");
            w.Dispose();
        }

        JavaSystem.Out.Println("TEST: open reader");
        IndexReader r = DirectoryReader.Open(dir);
        if (savedTerms == null)
        {
            savedTerms = FindTerms(r);
        }

        int numSavedTerms = savedTerms.Count;
        IList<BytesRef> bigOrdTerms = new List<BytesRef>(savedTerms.SubList(numSavedTerms - 10, numSavedTerms));
        JavaSystem.Out.Println("TEST: test big ord terms...");
        TestSavedTerms(r, bigOrdTerms);
        JavaSystem.Out.Println("TEST: test all saved terms...");
        TestSavedTerms(r, savedTerms);
        r.Dispose();
        JavaSystem.Out.Println("TEST: now CheckIndex...");
        CheckIndex.Status status = TestUtil.CheckIndex(dir);
        long tc = status.SegmentInfos[0].TermIndexStatus.TermCount;
        AssertTrue("count " + tc + " is not > " + int.MaxValue, tc > int.MaxValue);
        dir.Dispose();
        JavaSystem.Out.Println("TEST: done!");
    }

    private IList<BytesRef> FindTerms(IndexReader r)
    {
        JavaSystem.Out.Println("TEST: findTerms");
        TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetIterator();
        IList<BytesRef> savedTerms = new List<BytesRef>();
        int nextSave = TestUtil.NextInt(Random(), 500000, 1000000);
        BytesRef term;
        while ((term = termsEnum.Next()) != null)
        {
            if (--nextSave == 0)
            {
                savedTerms.Add(BytesRef.DeepCopyOf(term));
                JavaSystem.Out.Println("TEST: add " + term);
                nextSave = TestUtil.NextInt(Random(), 500000, 1000000);
            }
        }

        return savedTerms;
    }

    private void TestSavedTerms(IndexReader r, IList<BytesRef> terms)
    {
        JavaSystem.Out.Println("TEST: run " + terms.Count + " terms on reader=" + r);
        IndexSearcher s = NewSearcher(r);
        Collections.Shuffle(terms, Random());
        TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetIterator();
        bool failed = false;
        for (int iter = 0; iter < 10 * terms.Count; iter++)
        {
            BytesRef term = terms[Random().NextInt(terms.Count)];
            JavaSystem.Out.Println("TEST: search " + term);
            long t0 = JavaSystem.NanoTime();
            long count = s.Count(new TermQuery(new Term("field", term)));
            if (count <= 0)
            {
                JavaSystem.Out.Println("  FAILED: count=" + count);
                failed = true;
            }

            JavaSystem.Out.Println("  took " + TimeUnit.Nanoseconds.ToMillis(JavaSystem.NanoTime() - t0) + " ms");
            TermsEnum.SeekStatus result = termsEnum.SeekCeil(term);
            if (result != TermsEnum.SeekStatus.Found)
            {
                if (result == TermsEnum.SeekStatus.End)
                {
                    JavaSystem.Out.Println("  FAILED: got END");
                }
                else
                {
                    JavaSystem.Out.Println("  FAILED: wrong term: got " + termsEnum.Term);
                }

                failed = true;
            }
        }

        AssertFalse(failed);
    }
}
