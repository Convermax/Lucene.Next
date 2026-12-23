using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Codecs;
public class TestCodecUtil : LuceneTestCase
{
    public virtual void TestHeaderLength()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        input.Seek(CodecUtil.HeaderLength("FooBar"));
        AssertEquals("this is the data", input.ReadString());
        input.Dispose();
    }

    public virtual void TestWriteTooLongHeader()
    {
        StringBuilder tooLong = new StringBuilder();
        for (int i = 0; i < 128; i++)
        {
            tooLong.Append('a');
        }

        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CodecUtil.WriteHeader(output, tooLong.ToString(), 5);
        }));
    }

    public virtual void TestWriteNonAsciiHeader()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CodecUtil.WriteHeader(output, "ሴ", 5);
        }));
    }

    public virtual void TestReadHeaderWrongMagic()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        output.WriteInt(1234);
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
        {
            CodecUtil.CheckHeader(input, "bogus", 1, 1);
        }));
    }

    public virtual void TestChecksumEntireFile()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        CodecUtil.WriteFooter(output);
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        CodecUtil.ChecksumEntireFile(input);
        input.Dispose();
    }

    public virtual void TestCheckFooterValid()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        CodecUtil.WriteFooter(output);
        output.Dispose();
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(@out.ToDataInput(), "temp"));
        Exception mine = new Exception("fake exception");
        Exception expected = ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            CodecUtil.CheckFooter(input, mine);
        }));
        AssertEquals("fake exception", expected.GetMessage());
        Exception[] suppressed = expected.GetSuppressed();
        AssertEquals(1, suppressed.Length);
        AssertTrue(suppressed[0].GetMessage().Contains("checksum passed"));
        input.Dispose();
    }

    public virtual void TestCheckFooterValidAtFooter()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        CodecUtil.WriteFooter(output);
        output.Dispose();
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(@out.ToDataInput(), "temp"));
        CodecUtil.CheckHeader(input, "FooBar", 5, 5);
        AssertEquals("this is the data", input.ReadString());
        Exception mine = new Exception("fake exception");
        Exception expected = ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            CodecUtil.CheckFooter(input, mine);
        }));
        AssertEquals("fake exception", expected.GetMessage());
        Exception[] suppressed = expected.GetSuppressed();
        AssertEquals(1, suppressed.Length);
        AssertTrue(suppressed[0].GetMessage().Contains("checksum passed"));
        input.Dispose();
    }

    public virtual void TestCheckFooterValidPastFooter()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        CodecUtil.WriteFooter(output);
        output.Dispose();
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(@out.ToDataInput(), "temp"));
        CodecUtil.CheckHeader(input, "FooBar", 5, 5);
        AssertEquals("this is the data", input.ReadString());
        // bogusly read a byte too far (can happen)
        input.ReadByte();
        Exception mine = new Exception("fake exception");
        Lucene.Index.CorruptIndexException expected = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
        {
            CodecUtil.CheckFooter(input, mine);
        }));
        AssertTrue(expected.GetMessage().Contains("checksum status indeterminate"));
        Exception[] suppressed = expected.GetSuppressed();
        AssertEquals(1, suppressed.Length);
        AssertEquals("fake exception", suppressed[0].GetMessage());
        input.Dispose();
    }

    public virtual void TestCheckFooterInvalid()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        CodecUtil.WriteBEInt(output, CodecUtil.FOOTER_MAGIC);
        CodecUtil.WriteBEInt(output, 0);
        // write a bogus checksum
        CodecUtil.WriteBELong(output, 1234567);
        output.Dispose();
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(@out.ToDataInput(), "temp"));
        CodecUtil.CheckHeader(input, "FooBar", 5, 5);
        AssertEquals("this is the data", input.ReadString());
        Exception mine = new Exception("fake exception");
        Lucene.Index.CorruptIndexException expected = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
        {
            CodecUtil.CheckFooter(input, mine);
        }));
        AssertTrue(expected.GetMessage().Contains("checksum failed"));
        Exception[] suppressed = expected.GetSuppressed();
        AssertEquals(1, suppressed.Length);
        AssertEquals("fake exception", suppressed[0].GetMessage());
        input.Dispose();
    }

    public virtual void TestSegmentHeaderLength()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteIndexHeader(output, "FooBar", 5, StringHelper.RandomId(), "xyz");
        output.WriteString("this is the data");
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        input.Seek(CodecUtil.IndexHeaderLength("FooBar", "xyz"));
        AssertEquals("this is the data", input.ReadString());
        input.Dispose();
    }

    public virtual void TestWriteTooLongSuffix()
    {
        StringBuilder tooLong = new StringBuilder();
        for (int i = 0; i < 256; i++)
        {
            tooLong.Append('a');
        }

        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CodecUtil.WriteIndexHeader(output, "foobar", 5, StringHelper.RandomId(), tooLong.ToString());
        }));
    }

    public virtual void TestWriteVeryLongSuffix()
    {
        StringBuilder justLongEnough = new StringBuilder();
        for (int i = 0; i < 255; i++)
        {
            justLongEnough.Append('a');
        }

        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        byte[] id = StringHelper.RandomId();
        CodecUtil.WriteIndexHeader(output, "foobar", 5, id, justLongEnough.ToString());
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        CodecUtil.CheckIndexHeader(input, "foobar", 5, 5, id, justLongEnough.ToString());
        AssertEquals(input.GetFilePointer(), input.Length());
        AssertEquals(input.GetFilePointer(), CodecUtil.IndexHeaderLength("foobar", justLongEnough.ToString()));
        input.Dispose();
    }

    public virtual void TestWriteNonAsciiSuffix()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CodecUtil.WriteIndexHeader(output, "foobar", 5, StringHelper.RandomId(), "ሴ");
        }));
    }

    public virtual void TestReadBogusCRC()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        // bad
        CodecUtil.WriteBELong(output, -1L);
        // bad
        CodecUtil.WriteBELong(output, 1L << 32);
        // bad);
        CodecUtil.WriteBELong(output, -(1L << 32));
        // ok
        CodecUtil.WriteBELong(output, (1L << 32) - 1);
        output.Dispose();
        IndexInput input = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(@out.ToDataInput(), "temp"));
        // read 3 bogus values
        for (int i = 0; i < 3; i++)
        {
            ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                CodecUtil.ReadCRC(input);
            }));
        }

        // good value
        CodecUtil.ReadCRC(input);
    }

    public virtual void TestWriteBogusCRC()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        AtomicInt64 fakeChecksum = new AtomicInt64();
        // wrap the index input where we control the checksum for mocking
        Lucene.Store.IndexOutput fakeOutput = new AnonymousLuceneStoreIndexOutput("fake", "fake", output, fakeChecksum);
        // bad
        fakeChecksum.Set(-1L);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            CodecUtil.WriteCRC(fakeOutput);
        }));
        // bad
        fakeChecksum.Set(1L << 32);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            CodecUtil.WriteCRC(fakeOutput);
        }));
        // bad
        fakeChecksum.Set(-(1L << 32));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            CodecUtil.WriteCRC(fakeOutput);
        }));
        // ok
        fakeChecksum.Set((1L << 32) - 1);
        CodecUtil.WriteCRC(fakeOutput);
    }

    private sealed class AnonymousLuceneStoreIndexOutput : Lucene.Store.IndexOutput
    {
        public override void Dispose()
        {
            output.Dispose();
        }

        public override long GetFilePointer()
        {
            return output.GetFilePointer();
        }

        public override long GetChecksum()
        {
            return fakeChecksum.Get();
        }

        public override void WriteByte(byte b)
        {
            output.WriteByte(b);
        }

        public override void WriteBytes(byte[] b, int offset, int length)
        {
            output.WriteBytes(b, offset, length);
        }

        private readonly string resourceDescription;
        private readonly string name;
        private readonly Lucene.Store.IndexOutput output;
        private readonly AtomicInt64 fakeChecksum;
        public AnonymousLuceneStoreIndexOutput(string resourceDescription, string name, Lucene.Store.IndexOutput output, AtomicInt64 fakeChecksum) : base(resourceDescription, name)
        {
            this.output = output;
            this.fakeChecksum = fakeChecksum;
        }
    }

    public virtual void TestTruncatedFileThrowsCorruptIndexException()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.ChecksumEntireFile(input)));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("misplaced codec footer (file truncated?): length=0 but footerLength==16 (resource"));
        e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.RetrieveChecksum(input)));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("misplaced codec footer (file truncated?): length=0 but footerLength==16 (resource"));
    }

    public virtual void TestRetrieveChecksum()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
        {
            @out.WriteByte((byte)(42));
            CodecUtil.WriteFooter(@out);
        }

        using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
        {
            // no exception
            CodecUtil.RetrieveChecksum(@in, @in.Length());
            Lucene.Index.CorruptIndexException exception = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.RetrieveChecksum(@in, @in.Length() - 1)));
            AssertTrue(exception.GetMessage().Contains("too long"));
            AssertArrayEquals(new Exception[0], exception.GetSuppressed());
            exception = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.RetrieveChecksum(@in, @in.Length() + 1)));
            AssertTrue(exception.GetMessage().Contains("truncated"));
            AssertArrayEquals(new Exception[0], exception.GetSuppressed());
        }

        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bar", IOContext.DEFAULT))
        {
            for (int i = 0; i <= CodecUtil.FooterLength(); ++i)
            {
                @out.WriteByte((byte)(i));
            }
        }

        using (IndexInput @in = dir.OpenInput("bar", IOContext.DEFAULT))
        {
            Lucene.Index.CorruptIndexException exception = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.RetrieveChecksum(@in, @in.Length())));
            AssertTrue(exception.GetMessage().Contains("codec footer mismatch"));
            AssertArrayEquals(new Exception[0], exception.GetSuppressed());
            exception = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.RetrieveChecksum(@in, @in.Length() - 1)));
            AssertTrue(exception.GetMessage().Contains("too long"));
            exception = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() => CodecUtil.RetrieveChecksum(@in, @in.Length() + 1)));
            AssertTrue(exception.GetMessage().Contains("truncated"));
        }

        dir.Dispose();
    }

    public virtual void TestChecksumEntireFileWithMergeAbort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Store.IndexOutput output = dir.CreateOutput("large", IOContext.DEFAULT))
        {
            CodecUtil.WriteHeader(output, "FooBar", 5);
            byte[] data = new byte[128];
            for (int i = 0; i < 16; i++)
            {
                output.WriteBytes(data, data.Length);
            }

            CodecUtil.WriteFooter(output);
        }

        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, Lucene.Util.Version.LATEST, "test", 0, false, false, null, Collections.EmptyMap<string, string>(), new byte[StringHelper.ID_LENGTH], Collections.EmptyMap<string, string>(), null);
        SegmentCommitInfo sci = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        MergePolicy.OneMerge merge = new MergePolicy.OneMerge(ListUtils.Of(sci));
        merge.SetAborted();
        using (IndexInput input = dir.OpenInput("large", IOContext.DEFAULT))
        {
            // Use a small abort check interval so the test triggers on a small file
            ExpectThrows<MergePolicy.MergeAbortedException>(typeof(MergePolicy.MergeAbortedException), (() => CodecUtil.ChecksumEntireFile(input, merge, 100)));
        }

        dir.Dispose();
    }

    public virtual void TestChecksumEntireFileWithNonAbortedMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Store.IndexOutput output = dir.CreateOutput("large", IOContext.DEFAULT))
        {
            CodecUtil.WriteHeader(output, "FooBar", 5);
            byte[] data = new byte[128];
            for (int i = 0; i < 16; i++)
            {
                output.WriteBytes(data, data.Length);
            }

            CodecUtil.WriteFooter(output);
        }

        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, Lucene.Util.Version.LATEST, "test", 0, false, false, null, Collections.EmptyMap<string, string>(), new byte[StringHelper.ID_LENGTH], Collections.EmptyMap<string, string>(), null);
        SegmentCommitInfo sci = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        MergePolicy.OneMerge merge = new MergePolicy.OneMerge(ListUtils.Of(sci));
        using (IndexInput input = dir.OpenInput("large", IOContext.DEFAULT))
        {
            CodecUtil.ChecksumEntireFile(input, merge, 100);
        }

        dir.Dispose();
    }

    public virtual void TestChecksumEntireFileWithNullMerge()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        Lucene.Store.IndexOutput output = new ByteBuffersIndexOutput(@out, "temp", "temp");
        CodecUtil.WriteHeader(output, "FooBar", 5);
        output.WriteString("this is the data");
        CodecUtil.WriteFooter(output);
        output.Dispose();
        IndexInput input = new ByteBuffersIndexInput(@out.ToDataInput(), "temp");
        CodecUtil.ChecksumEntireFile(input, null);
        input.Dispose();
    }
}