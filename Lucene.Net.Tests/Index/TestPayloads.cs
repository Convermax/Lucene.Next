using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
public class TestPayloads : LuceneTestCase
{
    // Simple tests to test the Payload class
    public virtual void TestPayload()
    {
        BytesRef payload = new BytesRef("This is a test!");
        AssertEquals("Wrong payload length.", "This is a test!".Length(), payload.length);
        BytesRef clone = payload.Clone();
        AssertEquals(payload.length, clone.length);
        for (int i = 0; i < payload.length; i++)
        {
            AssertEquals(payload.bytes[i + payload.offset], clone.bytes[i + clone.offset]);
        }
    }

    // Tests whether the DocumentWriter and SegmentMerger correctly enable the
    // payload bit in the FieldInfo
    public virtual void TestPayloadFieldBit()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        PayloadAnalyzer analyzer = new PayloadAnalyzer();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        // this field won't have any payloads
        d.Add(NewTextField("f1", "This field has no payloads", Field.Store.NO));
        // this field will have payloads in all docs, however not for all term positions,
        // so this field is used to check if the DocumentWriter correctly enables the payloads bit
        // even if only some term positions have payloads
        d.Add(NewTextField("f2", "This field has payloads in all docs", Field.Store.NO));
        d.Add(NewTextField("f2", "This field has payloads in all docs NO PAYLOAD", Field.Store.NO));
        // this field is used to verify if the SegmentMerger enables payloads for a field if it has
        // payloads
        // enabled in only some documents
        d.Add(NewTextField("f3", "This field has payloads in some docs", Field.Store.NO));
        // only add payload data for field f2
        analyzer.SetPayloadData("f2", "somedata".GetBytes(StandardCharsets.UTF_8), 0, 1);
        writer.AddDocument(d);
        // flush
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.GetFieldInfos();
        AssertFalse("Payload field bit should not be set.", fi.FieldInfo("f1").HasPayloads());
        AssertTrue("Payload field bit should be set.", fi.FieldInfo("f2").HasPayloads());
        AssertFalse("Payload field bit should not be set.", fi.FieldInfo("f3").HasPayloads());
        reader.Dispose();
        // now we add another document which has payloads for field f3 and verify if the SegmentMerger
        // enabled payloads for that field
        // Clear payload state for each field
        analyzer = new PayloadAnalyzer();
        writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetOpenMode(OpenMode.CREATE));
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(NewTextField("f1", "This field has no payloads", Field.Store.NO));
        d.Add(NewTextField("f2", "This field has payloads in all docs", Field.Store.NO));
        d.Add(NewTextField("f2", "This field has payloads in all docs", Field.Store.NO));
        d.Add(NewTextField("f3", "This field has payloads in some docs", Field.Store.NO));
        // add payload data for field f2 and f3
        analyzer.SetPayloadData("f2", "somedata".GetBytes(StandardCharsets.UTF_8), 0, 1);
        analyzer.SetPayloadData("f3", "somedata".GetBytes(StandardCharsets.UTF_8), 0, 3);
        writer.AddDocument(d);
        // force merge
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        fi = reader.GetFieldInfos();
        AssertFalse("Payload field bit should not be set.", fi.FieldInfo("f1").HasPayloads());
        AssertTrue("Payload field bit should be set.", fi.FieldInfo("f2").HasPayloads());
        AssertTrue("Payload field bit should be set.", fi.FieldInfo("f3").HasPayloads());
        reader.Dispose();
        ram.Dispose();
    }

    // Tests if payloads are correctly stored and loaded.
    public virtual void TestPayloadsEncoding()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        PerformTest(dir);
        dir.Dispose();
    }

    // builds an index with payloads in the given Directory and performs
    // different tests to verify the payload encoding
    private void PerformTest(Org.Apache.Lucene.Store.Directory dir)
    {
        PayloadAnalyzer analyzer = new PayloadAnalyzer();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetOpenMode(OpenMode.CREATE).SetMergePolicy(NewLogMergePolicy()));
        // should be in sync with value in TermInfosWriter
        int skipInterval = 16;
        int numTerms = 5;
        string fieldName = "f1";
        int numDocs = skipInterval + 1;
        // create content for the test documents with just a few terms
        Term[] terms = GenerateTerms(fieldName, numTerms);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < terms.Length; i++)
        {
            sb.Append(terms[i].Text());
            sb.Append(" ");
        }

        string content = sb.ToString();
        int payloadDataLength = numTerms * numDocs * 2 + numTerms * numDocs * (numDocs - 1) / 2;
        byte[] payloadData = GenerateRandomData(payloadDataLength);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(NewTextField(fieldName, content, Field.Store.NO));
        // add the same document multiple times to have the same payload lengths for all
        // occurrences within two consecutive skip intervals
        int offset = 0;
        for (int i = 0; i < 2 * numDocs; i++)
        {
            analyzer.SetPayloadData(fieldName, payloadData, offset, 1);
            offset += numTerms;
            writer.AddDocument(d);
        }

        // make sure we create more than one segment to test merging
        writer.Commit();
        // now we make sure to have different payload lengths next at the next skip point
        for (int i = 0; i < numDocs; i++)
        {
            analyzer.SetPayloadData(fieldName, payloadData, offset, i);
            offset += i * numTerms;
            writer.AddDocument(d);
        }

        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        /*
         * Verify the index
         * first we test if all payloads are stored correctly
         */
        IndexReader reader = DirectoryReader.Open(dir);
        byte[] verifyPayloadData = new byte[payloadDataLength];
        offset = 0;
        PostingsEnum[] tps = new PostingsEnum[numTerms];
        for (int i = 0; i < numTerms; i++)
        {
            tps[i] = MultiTerms.GetTermPostingsEnum(reader, terms[i].Field(), new BytesRef(terms[i].Text()));
        }

        while (tps[0].NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            for (int i = 1; i < numTerms; i++)
            {
                tps[i].NextDoc();
            }

            int freq = tps[0].Freq();
            for (int i = 0; i < freq; i++)
            {
                for (int j = 0; j < numTerms; j++)
                {
                    tps[j].NextPosition();
                    BytesRef br = tps[j].GetPayload();
                    if (br != null)
                    {
                        Array.Copy(br.bytes, br.offset, verifyPayloadData, offset, br.length);
                        offset += br.length;
                    }
                }
            }
        }

        AssertByteArrayEquals(payloadData, verifyPayloadData);
        /*
         *  test lazy skipping
         */
        PostingsEnum tp = MultiTerms.GetTermPostingsEnum(reader, terms[0].Field(), new BytesRef(terms[0].Text()));
        tp.NextDoc();
        tp.NextPosition();
        // NOTE: prior rev of this test was failing to first
        // call next here:
        tp.NextDoc();
        // now we don't read this payload
        tp.NextPosition();
        BytesRef payload = tp.GetPayload();
        AssertEquals("Wrong payload length.", 1, payload.length);
        AssertEquals(payload.bytes[payload.offset], payloadData[numTerms]);
        tp.NextDoc();
        tp.NextPosition();
        // we don't read this payload and skip to a different document
        tp.Advance(5);
        tp.NextPosition();
        payload = tp.GetPayload();
        AssertEquals("Wrong payload length.", 1, payload.length);
        AssertEquals(payload.bytes[payload.offset], payloadData[5 * numTerms]);
        /*
         * Test different lengths at skip points
         */
        tp = MultiTerms.GetTermPostingsEnum(reader, terms[1].Field(), new BytesRef(terms[1].Text()));
        tp.NextDoc();
        tp.NextPosition();
        AssertEquals("Wrong payload length.", 1, tp.GetPayload().length);
        tp.Advance(skipInterval - 1);
        tp.NextPosition();
        AssertEquals("Wrong payload length.", 1, tp.GetPayload().length);
        tp.Advance(2 * skipInterval - 1);
        tp.NextPosition();
        AssertEquals("Wrong payload length.", 1, tp.GetPayload().length);
        tp.Advance(3 * skipInterval - 1);
        tp.NextPosition();
        AssertEquals("Wrong payload length.", 3 * skipInterval - 2 * numDocs - 1, tp.GetPayload().length);
        reader.Dispose();
        // test long payload
        analyzer = new PayloadAnalyzer();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetOpenMode(OpenMode.CREATE));
        string singleTerm = "lucene";
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(NewTextField(fieldName, singleTerm, Field.Store.NO));
        // add a payload whose length is greater than the buffer size of BufferedIndexOutput
        payloadData = GenerateRandomData(2000);
        analyzer.SetPayloadData(fieldName, payloadData, 100, 1500);
        writer.AddDocument(d);
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        tp = MultiTerms.GetTermPostingsEnum(reader, fieldName, new BytesRef(singleTerm));
        tp.NextDoc();
        tp.NextPosition();
        BytesRef br = tp.GetPayload();
        verifyPayloadData = new byte[br.length];
        byte[] portion = new byte[1500];
        Array.Copy(payloadData, 100, portion, 0, 1500);
        AssertByteArrayEquals(portion, br.bytes, br.offset, br.length);
        reader.Dispose();
    }

    private void GenerateRandomData(byte[] data)
    {
        // this test needs the random data to be valid unicode
        string s = TestUtil.RandomFixedByteLengthUnicodeString(Random(), data.Length);
        byte[] b = s.GetBytes(StandardCharsets.UTF_8);
        if (!(b.Length == data.Length))
            Debug.Fail("b.length==data.length");
        Array.Copy(b, 0, data, 0, b.Length);
    }

    private byte[] GenerateRandomData(int n)
    {
        byte[] data = new byte[n];
        GenerateRandomData(data);
        return data;
    }

    private Term[] GenerateTerms(string fieldName, int n)
    {
        int maxDigits = (int)((Math.Log(n) / Math.Log(10)));
        Term[] terms = new Term[n];
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            sb.SetLength(0);
            sb.Append("t");
            int zeros = maxDigits - (int)((Math.Log(i) / Math.Log(10)));
            for (int j = 0; j < zeros; j++)
            {
                sb.Append("0");
            }

            sb.Append(i);
            terms[i] = new Term(fieldName, sb.ToString());
        }

        return terms;
    }

    internal virtual void AssertByteArrayEquals(byte[] b1, byte[] b2)
    {
        if (b1.Length != b2.Length)
        {
            Fail("Byte arrays have different lengths: " + b1.Length + ", " + b2.Length);
        }

        for (int i = 0; i < b1.Length; i++)
        {
            if (b1[i] != b2[i])
            {
                Fail("Byte arrays different at index " + i + ": " + b1[i] + ", " + b2[i]);
            }
        }
    }

    internal virtual void AssertByteArrayEquals(byte[] b1, byte[] b2, int b2offset, int b2length)
    {
        if (b1.Length != b2length)
        {
            Fail("Byte arrays have different lengths: " + b1.Length + ", " + b2length);
        }

        for (int i = 0; i < b1.Length; i++)
        {
            if (b1[i] != b2[b2offset + i])
            {
                Fail("Byte arrays different at index " + i + ": " + b1[i] + ", " + b2[b2offset + i]);
            }
        }
    }

    internal class PayloadData
    {
        internal byte[] data;
        internal int offset;
        internal int length;
        internal PayloadData(byte[] data, int offset, int length)
        {
            this.data = data;
            this.offset = offset;
            this.length = length;
        }
    }

    /// <summary>
    /// This Analyzer uses an MockTokenizer and PayloadFilter.
    /// </summary>
    private class PayloadAnalyzer : Analyzer
    {
        internal Dictionary<string, PayloadData> fieldToData = new Dictionary();
        public PayloadAnalyzer() : base(PER_FIELD_REUSE_STRATEGY)
        {
        }

        internal virtual void SetPayloadData(string field, byte[] data, int offset, int length)
        {
            fieldToData.Put(field, new PayloadData(data, offset, length));
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            PayloadData payload = fieldToData[fieldName];
            Tokenizer ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream tokenStream = (payload != null) ? new PayloadFilter(ts, fieldName, fieldToData) : ts;
            return new TokenStreamComponents(ts, tokenStream);
        }
    }

    /// <summary>
    /// This Filter adds payloads to the tokens.
    /// </summary>
    private class PayloadFilter : TokenFilter
    {
        internal PayloadAttribute payloadAtt;
        internal CharTermAttribute termAttribute;
        private Dictionary<string, PayloadData> fieldToData;
        private string fieldName;
        private PayloadData payloadData;
        private int offset;
        public PayloadFilter(TokenStream @in, string fieldName, Dictionary<string, PayloadData> fieldToData) : base(@in)
        {
            this.fieldToData = fieldToData;
            this.fieldName = fieldName;
            payloadAtt = AddAttribute(typeof(PayloadAttribute));
            termAttribute = AddAttribute(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            bool hasNext = input.IncrementToken();
            if (!hasNext)
            {
                return false;
            }

            // Some values of the same field are to have payloads and others not
            if (offset + payloadData.length <= payloadData.data.Length && !termAttribute.ToString().EndsWith("NO PAYLOAD"))
            {
                BytesRef p = new BytesRef(payloadData.data, offset, payloadData.length);
                payloadAtt.SetPayload(p);
                offset += payloadData.length;
            }
            else
            {
                payloadAtt.SetPayload(null);
            }

            return true;
        }

        public override void Reset()
        {
            base.Reset();
            this.payloadData = fieldToData[fieldName];
            this.offset = payloadData.offset;
        }
    }

    public virtual void TestThreadSafety()
    {
        int numThreads = 5;
        int numDocs = AtLeast(50);
        ByteArrayPool pool = new ByteArrayPool(numThreads, 5);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        string field = "test";
        ThreadWrapper[] ingesters = new ThreadWrapper[numThreads];
        for (int i = 0; i < numThreads; i++)
        {
            ingesters[i] = new AnonymousThreadWrapper(numDocs, field, pool, writer);
            ingesters[i].Start();
        }

        for (int i = 0; i < numThreads; i++)
        {
            ingesters[i].Join();
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum terms = MultiTerms.GetTerms(reader, field).GetEnumerator();
        PostingsEnum tp = null;
        while (terms.Next() != null)
        {
            string termText = terms.Term().Utf8ToString();
            tp = terms.Postings(tp, PostingsEnum.PAYLOADS);
            while (tp.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                int freq = tp.Freq();
                for (int i = 0; i < freq; i++)
                {
                    tp.NextPosition();
                    BytesRef payload = tp.GetPayload();
                    AssertEquals(termText, payload.Utf8ToString());
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
        AssertEquals(pool.Count, numThreads);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                for (int j = 0; j < numDocs; j++)
                {
                    Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                    d.Add(new TextField(field, new PoolingPayloadTokenStream(pool)));
                    writer.AddDocument(d);
                }
            }
            catch (Exception e)
            {
                e.PrintStackTrace();
                Fail(e.ToString());
            }
        }

        private readonly int numDocs;
        private readonly string field;
        private readonly ByteArrayPool pool;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        public AnonymousThreadWrapper(int numDocs, string field, ByteArrayPool pool, Org.Apache.Lucene.Index.IndexWriter writer)
        {
            this.numDocs = numDocs;
            this.field = field;
            this.pool = pool;
            this.writer = writer;
        }
    }

    private class PoolingPayloadTokenStream : TokenStream
    {
        private byte[] payload;
        private bool first;
        private ByteArrayPool pool;
        private string term;
        internal CharTermAttribute termAtt;
        internal PayloadAttribute payloadAtt;
        internal PoolingPayloadTokenStream(ByteArrayPool pool)
        {
            this.pool = pool;
            payload = pool.Get();
            this.pclass.GenerateRandomData(payload);
            term = new string (payload, StandardCharsets.UTF_8);
            first = true;
            payloadAtt = AddAttribute(typeof(PayloadAttribute));
            termAtt = AddAttribute(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (!first)
                return false;
            first = false;
            ClearAttributes();
            termAtt.Append(term);
            payloadAtt.SetPayload(new BytesRef(payload));
            return true;
        }

        public override void Dispose()
        {
            pool.Release(payload);
        }

        private readonly TestPayloads pclass;
    }

    private class ByteArrayPool
    {
        private IList<byte[]> pool;
        internal ByteArrayPool(int capacity, int size)
        {
            pool = new List();
            for (int i = 0; i < capacity; i++)
            {
                pool.Add(new byte[size]);
            }
        }

        internal virtual byte[] Get()
        {
            lock (this)
            {
                return pool.Remove(0);
            }
        }

        internal virtual void Release(byte[] b)
        {
            lock (this)
            {
                pool.Add(b);
            }
        }

        internal virtual int Size()
        {
            lock (this)
            {
                return pool.Count;
            }
        }
    }

    public virtual void TestAcrossFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("hasMaybepayload", "here we go", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        writer = new RandomIndexWriter(Random(), dir, new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("hasMaybepayload2", "here we go", Field.Store.YES));
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// some docs have payload att, some not
    /// </summary>
    public virtual void TestMixupDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("here we go"));
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", ts, TextField.TYPE_NOT_STORED);
        doc.Add(field);
        writer.AddDocument(doc);
        Token withPayload = new Token("withPayload", 0, 11);
        withPayload.SetPayload(new BytesRef("test"));
        ts = new CannedTokenStream(withPayload);
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        field.SetTokenStream(ts);
        writer.AddDocument(doc);
        ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("another"));
        field.SetTokenStream(ts);
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(reader, "field").GetEnumerator();
        AssertTrue(te.SeekExact(new BytesRef("withPayload")));
        PostingsEnum de = te.Postings(null, PostingsEnum.PAYLOADS);
        de.NextDoc();
        de.NextPosition();
        AssertEquals(new BytesRef("test"), de.GetPayload());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// some field instances have payload att, some not
    /// </summary>
    public virtual void TestMixupMultiValued()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", ts, TextField.TYPE_NOT_STORED);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("here we go"));
        field.SetTokenStream(ts);
        doc.Add(field);
        Token withPayload = new Token("withPayload", 0, 11);
        withPayload.SetPayload(new BytesRef("test"));
        ts = new CannedTokenStream(withPayload);
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        Org.Apache.Lucene.Document.Field field2 = new Org.Apache.Lucene.Document.Field("field", ts, TextField.TYPE_NOT_STORED);
        doc.Add(field2);
        ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("nopayload"));
        Org.Apache.Lucene.Document.Field field3 = new Org.Apache.Lucene.Document.Field("field", ts, TextField.TYPE_NOT_STORED);
        doc.Add(field3);
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        LeafReader sr = GetOnlyLeafReader(reader);
        PostingsEnum de = sr.Postings(new Term("field", "withPayload"), PostingsEnum.PAYLOADS);
        de.NextDoc();
        de.NextPosition();
        AssertEquals(new BytesRef("test"), de.GetPayload());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }
}