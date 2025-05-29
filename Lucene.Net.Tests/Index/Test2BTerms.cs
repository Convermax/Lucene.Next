using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Analysis;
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
[SuppressCodecs("SimpleText", "Direct")]
[Monster("very slow, use 5g minimum heap")]
[TimeoutSuite(millis: 80 * TimeUnits.HOUR)]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BTerms : LuceneTestCase
{
    private static readonly int TOKEN_LEN = 5;
    private static readonly BytesRef bytes = new BytesRef(TOKEN_LEN);
    private sealed class MyTokenStream : TokenStream
    {
        private readonly int tokensPerDoc;
        private int tokenCount;
        public readonly IList<BytesRef> savedTerms = new List();
        private int nextSave;
        private long termCounter;
        private readonly Random random;
        public MyTokenStream(Random random, int tokensPerDoc) : base(new MyAttributeFactory(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY))
        {
            this.tokensPerDoc = tokensPerDoc;
            AddAttribute(typeof(TermToBytesRefAttribute));
            bytes.length = TOKEN_LEN;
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
                bytes.bytes[i] = (byte)(((termCounter >> shift) & 0xFF));
                shift -= 8;
            }

            termCounter++;
            tokenCount++;
            if (--nextSave == 0)
            {
                savedTerms.Add(BytesRef.DeepCopyOf(bytes));
                System.@out.Println("TEST: save term=" + bytes);
                nextSave = TestUtil.NextInt(random, 500000, 1000000);
            }

            return true;
        }

        public override void Reset()
        {
            tokenCount = 0;
        }

        private sealed class MyTermAttributeImpl : AttributeImpl, TermToBytesRefAttribute
        {
            public BytesRef GetBytesRef()
            {
                return bytes;
            }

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
                reflector.Reflect(typeof(TermToBytesRefAttribute), "bytes", GetBytesRef());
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
                if (attClass == typeof(TermToBytesRefAttribute))
                    return new MyTermAttributeImpl();
                if (typeof(CharTermAttribute).IsAssignableFrom(attClass))
                    throw new ArgumentException("no");
                return @delegate.CreateAttributeInstance(attClass);
            }
        }
    }

    public virtual void Test2BTerms()
    {
        System.@out.Println("Starting Test2B");
        long TERM_COUNT = ((long)(int.MaxValue)) + 100000000;
        int TERMS_PER_DOC = TestUtil.NextInt(Random(), 100000, 1000000);
        IList<BytesRef> savedTerms = null;
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BTerms"));
        // MockDirectoryWrapper dir = newFSDirectory(new File("/p/lucene/indices/2bindex"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        // don't double-checkindex
        dir.SetCheckIndexOnClose(false);
        if (true)
        {
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
            MergePolicy mp = w.GetConfig().GetMergePolicy();
            if (mp is LogByteSizeMergePolicy)
            {
                // 1 petabyte:
                ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1024 * 1024 * 1024);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            MyTokenStream ts = new MyTokenStream(Random(), TERMS_PER_DOC);
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            customType.SetIndexOptions(IndexOptions.DOCS);
            customType.SetOmitNorms(true);
            Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", ts, customType);
            doc.Add(field);
            // w.setInfoStream(System.out);
            int numDocs = (int)((TERM_COUNT / TERMS_PER_DOC));
            System.@out.Println("TERMS_PER_DOC=" + TERMS_PER_DOC);
            System.@out.Println("numDocs=" + numDocs);
            for (int i = 0; i < numDocs; i++)
            {
                long t0 = System.NanoTime();
                w.AddDocument(doc);
                System.@out.Println(i + " of " + numDocs + " " + TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms");
            }

            savedTerms = ts.savedTerms;
            System.@out.Println("TEST: full merge");
            w.ForceMerge(1);
            System.@out.Println("TEST: close writer");
            w.Dispose();
        }

        System.@out.Println("TEST: open reader");
        IndexReader r = DirectoryReader.Open(dir);
        if (savedTerms == null)
        {
            savedTerms = FindTerms(r);
        }

        int numSavedTerms = savedTerms.Count;
        IList<BytesRef> bigOrdTerms = new List(savedTerms.SubList(numSavedTerms - 10, numSavedTerms));
        System.@out.Println("TEST: test big ord terms...");
        TestSavedTerms(r, bigOrdTerms);
        System.@out.Println("TEST: test all saved terms...");
        TestSavedTerms(r, savedTerms);
        r.Dispose();
        System.@out.Println("TEST: now CheckIndex...");
        CheckIndex.Status status = TestUtil.CheckIndex(dir);
        long tc = status.segmentInfos[0].termIndexStatus.termCount;
        AssertTrue("count " + tc + " is not > " + int.MaxValue, tc > int.MaxValue);
        dir.Dispose();
        System.@out.Println("TEST: done!");
    }

    private IList<BytesRef> FindTerms(IndexReader r)
    {
        System.@out.Println("TEST: findTerms");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
        IList<BytesRef> savedTerms = new List();
        int nextSave = TestUtil.NextInt(Random(), 500000, 1000000);
        BytesRef term;
        while ((term = termsEnum.Next()) != null)
        {
            if (--nextSave == 0)
            {
                savedTerms.Add(BytesRef.DeepCopyOf(term));
                System.@out.Println("TEST: add " + term);
                nextSave = TestUtil.NextInt(Random(), 500000, 1000000);
            }
        }

        return savedTerms;
    }

    private void TestSavedTerms(IndexReader r, IList<BytesRef> terms)
    {
        System.@out.Println("TEST: run " + terms.Count + " terms on reader=" + r);
        IndexSearcher s = NewSearcher(r);
        Collections.Shuffle(terms, Random());
        Org.Apache.Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
        bool failed = false;
        for (int iter = 0; iter < 10 * terms.Count; iter++)
        {
            BytesRef term = terms[Random().NextInt(terms.Count)];
            System.@out.Println("TEST: search " + term);
            long t0 = System.NanoTime();
            long count = s.Count(new TermQuery(new Term("field", term)));
            if (count <= 0)
            {
                System.@out.Println("  FAILED: count=" + count);
                failed = true;
            }

            System.@out.Println("  took " + TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms");
            TermsEnum.SeekStatus result = termsEnum.SeekCeil(term);
            if (result != TermsEnum.SeekStatus.FOUND)
            {
                if (result == TermsEnum.SeekStatus.END)
                {
                    System.@out.Println("  FAILED: got END");
                }
                else
                {
                    System.@out.Println("  FAILED: wrong term: got " + termsEnum.Term());
                }

                failed = true;
            }
        }

        AssertFalse(failed);
    }
}