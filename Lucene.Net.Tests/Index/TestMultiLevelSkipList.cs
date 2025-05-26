using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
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
public class TestMultiLevelSkipList : LuceneTestCase
{
    internal class CountingDirectory : MockDirectoryWrapper
    {
        public CountingDirectory(Org.Apache.Lucene.Store.Directory @delegate) : base(Random(), @delegate)
        {
        }

        public override IndexInput OpenInput(string fileName, Org.Apache.Lucene.Store.IOContext context)
        {
            IndexInput @in = base.OpenInput(fileName, context);
            if (fileName.EndsWith(".frq"))
                @in = new CountingStream(@in);
            return @in;
        }
    }

    public override void SetUp()
    {
        base.SetUp();
        counter = 0;
    }

    public virtual void TestSimpleSkip()
    {
        Org.Apache.Lucene.Store.Directory dir = new CountingDirectory(new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new PayloadAnalyzer()).SetCodec(TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat())).SetMergePolicy(NewLogMergePolicy()));
        Term term = new Term("test", "a");
        for (int i = 0; i < 5000; i++)
        {
            Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
            d1.Add(NewTextField(term.Field(), term.Text(), Field.Store.NO));
            writer.AddDocument(d1);
        }

        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(dir));
        for (int i = 0; i < 2; i++)
        {
            counter = 0;
            PostingsEnum tp = reader.Postings(term, PostingsEnum.ALL);
            // no skips
            CheckSkipTo(tp, 14, 185);
            // one skip on level 0
            CheckSkipTo(tp, 17, 190);
            // one skip on level 1, two on level 0
            CheckSkipTo(tp, 287, 200);
            // this test would fail if we had only one skip level,
            // because than more bytes would be read from the freqStream
            // one skip on level 2
            CheckSkipTo(tp, 4800, 250);
        }
    }

    public virtual void CheckSkipTo(PostingsEnum tp, int target, int maxCounter)
    {
        tp.Advance(target);
        if (maxCounter < counter)
        {
            Fail("Too many bytes read: " + counter + " vs " + maxCounter);
        }

        AssertEquals("Wrong document " + tp.DocID() + " after skipTo target " + target, target, tp.DocID());
        AssertEquals("Frequency is not 1: " + tp.Freq(), 1, tp.Freq());
        tp.NextPosition();
        BytesRef b = tp.GetPayload();
        AssertEquals(1, b.length);
        AssertEquals("Wrong payload for the target " + target + ": " + b.bytes[b.offset], (byte)(target), b.bytes[b.offset]);
    }

    private class PayloadAnalyzer : Analyzer
    {
        private readonly AtomicInt32 payloadCount = new AtomicInt32(-1);
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new PayloadFilter(payloadCount, tokenizer));
        }
    }

    private class PayloadFilter : TokenFilter
    {
        internal PayloadAttribute payloadAtt;
        private AtomicInt32 payloadCount;
        protected PayloadFilter(AtomicInt32 payloadCount, TokenStream input) : base(input)
        {
            this.payloadCount = payloadCount;
            payloadAtt = AddAttribute(typeof(PayloadAttribute));
        }

        public override bool IncrementToken()
        {
            bool hasNext = input.IncrementToken();
            if (hasNext)
            {
                payloadAtt.SetPayload(new BytesRef(new byte[] { (byte)(payloadCount.IncrementAndGet()) }));
            }

            return hasNext;
        }
    }

    private int counter = 0;
    // Simply extends IndexInput in a way that we are able to count the number
    // of bytes read
    internal class CountingStream : FilterIndexInput
    {
        internal CountingStream(IndexInput input) : base("CountingStream(" + input + ")", input)
        {
        }

        public override byte ReadByte()
        {
            this.counter++;
            return @in.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            this.counter += len;
            @in.ReadBytes(b, offset, len);
        }

        public override CountingStream Clone()
        {
            return new CountingStream(@in.Clone());
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return new CountingStream(@in.Slice(sliceDescription, offset, length));
        }
    }
}