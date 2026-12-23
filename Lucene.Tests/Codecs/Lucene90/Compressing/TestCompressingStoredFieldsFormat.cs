using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Index;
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

namespace Lucene.Codecs.Lucene90.Compressing;
public class TestCompressingStoredFieldsFormat : BaseStoredFieldsFormatTestCase
{
    internal static readonly long SECOND = 1000L;
    internal static readonly long HOUR = 60 * 60 * SECOND;
    internal static readonly long DAY = 24 * HOUR;
    protected override Codec GetCodec()
    {
        if (TEST_NIGHTLY)
        {
            return CompressingCodec.RandomInstance(Random());
        }
        else
        {
            return CompressingCodec.ReasonableInstance(Random());
        }
    }

    public virtual void TestDictionaryReuse()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new LZ4WithPresetCompressingCodec(4096, 2, false, 8)).SetMaxBufferedDocs(Lucene.Index.IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(Lucene.Index.IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB).SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                string[] values = new string[] { "a".Repeat(512), "b".Repeat(512), null, "c".Repeat(512), "d".Repeat(512), "e".Repeat(512), "f".Repeat(512) };
                foreach (string value in values)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (value != null)
                    {
                        doc.Add(new StoredField("text", value));
                    }

                    writer.AddDocument(doc);
                }

                using (DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    AssertEquals(1, reader.Leaves().Count);
                    var fields = reader.StoredFields();
                    // Docs 0 and 1 share one chunk; docs 2 (empty) and 3 share the next; docs 4 and 5 share
                    // the next.
                    foreach (int doc in new int[] { 0, 1, 2, 3, 4, 5, 3, 0, 2, 3 })
                    {
                        AssertEquals(values[doc], fields.Document(doc).Get("text"));
                    }
                }
            }
        }
    }

    public virtual void TestUnknownTypeFlagIsCorruptIndex()
    {
        IndexInput source = new ByteBuffersIndexInput(new ByteBuffersDataInput(ListUtils.Of(Special.ByteBuffer.Allocate(1))), "test.fdt");
        ByteArrayDataInput @in = new ByteArrayDataInput(new byte[8]);
        foreach (int bits in new int[] { 6, 7 })
        {
            CorruptIndexException readException = ExpectThrows<CorruptIndexException>(typeof(CorruptIndexException), () => Lucene90CompressingStoredFieldsReader.ReadField(@in, new DocumentStoredFieldVisitor(), null, bits, source));
            AssertTrue(readException.GetMessage().Contains("test.fdt"));

            CorruptIndexException skipException = ExpectThrows<CorruptIndexException>(typeof(CorruptIndexException), () => Lucene90CompressingStoredFieldsReader.SkipField(@in, bits, source));
            AssertTrue(skipException.GetMessage().Contains("test.fdt"));
        }
    }

    public virtual void TestZFloat()
    {
        // we never need more than 5 bytes
        byte[] buffer = new byte[5];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(buffer);
        ByteArrayDataInput @in = new ByteArrayDataInput(buffer);
        // round-trip small integer values
        for (int i = short.MinValue; i < short.MaxValue; i++)
        {
            float f = (float)(i);
            Lucene90CompressingStoredFieldsWriter.WriteZFloat(@out, f);
            @in.Reset(buffer, 0, @out.GetPosition());
            float g = Lucene90CompressingStoredFieldsReader.ReadZFloat(@in);
            AssertTrue(@in.Eof());
            AssertEquals(FloatUtils.FloatToIntBits(f), FloatUtils.FloatToIntBits(g));
            // check that compression actually works
            if (i >= -1 && i <= 123)
            {
                // single byte compression
                AssertEquals(1, @out.GetPosition());
            }

            @out.Reset(buffer);
        }

        // round-trip special values
        float[] special = new[]
        {
            -0.0F,
            +0.0F,
            float.NegativeInfinity,
            float.PositiveInfinity,
            float.Epsilon,
            float.MaxValue,
            float.NaN
        };
        foreach (float f in special)
        {
            Lucene90CompressingStoredFieldsWriter.WriteZFloat(@out, f);
            @in.Reset(buffer, 0, @out.GetPosition());
            float g = Lucene90CompressingStoredFieldsReader.ReadZFloat(@in);
            AssertTrue(@in.Eof());
            AssertEquals(FloatUtils.FloatToIntBits(f), FloatUtils.FloatToIntBits(g));
            @out.Reset(buffer);
        }

        // round-trip random values
        Random r = Random();
        for (int i = 0; i < 100000; i++)
        {
            float f = r.NextFloat() * (Random().NextInt(100) - 50);
            Lucene90CompressingStoredFieldsWriter.WriteZFloat(@out, f);
            AssertTrue("length=" + @out.GetPosition() + ", f=" + f, @out.GetPosition() <= ((FloatUtils.FloatToIntBits(f) >>> 31) == 1 ? 5 : 4));
            @in.Reset(buffer, 0, @out.GetPosition());
            float g = Lucene90CompressingStoredFieldsReader.ReadZFloat(@in);
            AssertTrue(@in.Eof());
            AssertEquals(FloatUtils.FloatToIntBits(f), FloatUtils.FloatToIntBits(g));
            @out.Reset(buffer);
        }
    }

    public virtual void TestZDouble()
    {
        // we never need more than 9 bytes
        byte[] buffer = new byte[9];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(buffer);
        ByteArrayDataInput @in = new ByteArrayDataInput(buffer);
        // round-trip small integer values
        for (int i = short.MinValue; i < short.MaxValue; i++)
        {
            double x = (double)(i);
            Lucene90CompressingStoredFieldsWriter.WriteZDouble(@out, x);
            @in.Reset(buffer, 0, @out.GetPosition());
            double y = Lucene90CompressingStoredFieldsReader.ReadZDouble(@in);
            AssertTrue(@in.Eof());
            AssertEquals(DoubleUtils.DoubleToInt64Bits(x), DoubleUtils.DoubleToInt64Bits(y));
            // check that compression actually works
            if (i >= -1 && i <= 124)
            {
                // single byte compression
                AssertEquals(1, @out.GetPosition());
            }

            @out.Reset(buffer);
        }

        // round-trip special values
        double[] special = new[]
        {
            -0.0D,
            +0.0D,
            double.NegativeInfinity,
            double.PositiveInfinity,
            double.Epsilon,
            double.MaxValue,
            double.NaN
        };
        foreach (double x in special)
        {
            Lucene90CompressingStoredFieldsWriter.WriteZDouble(@out, x);
            @in.Reset(buffer, 0, @out.GetPosition());
            double y = Lucene90CompressingStoredFieldsReader.ReadZDouble(@in);
            AssertTrue(@in.Eof());
            AssertEquals(DoubleUtils.DoubleToInt64Bits(x), DoubleUtils.DoubleToInt64Bits(y));
            @out.Reset(buffer);
        }

        // round-trip random values
        Random r = Random();
        for (int i = 0; i < 100000; i++)
        {
            double x = r.NextDouble() * (Random().NextInt(100) - 50);
            Lucene90CompressingStoredFieldsWriter.WriteZDouble(@out, x);
            AssertTrue("length=" + @out.GetPosition() + ", d=" + x, @out.GetPosition() <= (x < 0 ? 9 : 8));
            @in.Reset(buffer, 0, @out.GetPosition());
            double y = Lucene90CompressingStoredFieldsReader.ReadZDouble(@in);
            AssertTrue(@in.Eof());
            AssertEquals(DoubleUtils.DoubleToInt64Bits(x), DoubleUtils.DoubleToInt64Bits(y));
            @out.Reset(buffer);
        }

        // same with floats
        for (int i = 0; i < 100000; i++)
        {
            double x = (double)((r.NextFloat() * (Random().NextInt(100) - 50)));
            Lucene90CompressingStoredFieldsWriter.WriteZDouble(@out, x);
            AssertTrue("length=" + @out.GetPosition() + ", d=" + x, @out.GetPosition() <= 5);
            @in.Reset(buffer, 0, @out.GetPosition());
            double y = Lucene90CompressingStoredFieldsReader.ReadZDouble(@in);
            AssertTrue(@in.Eof());
            AssertEquals(DoubleUtils.DoubleToInt64Bits(x), DoubleUtils.DoubleToInt64Bits(y));
            @out.Reset(buffer);
        }
    }

    public virtual void TestTLong()
    {
        // we never need more than 10 bytes
        byte[] buffer = new byte[10];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(buffer);
        ByteArrayDataInput @in = new ByteArrayDataInput(buffer);
        // round-trip small integer values
        for (int i = short.MinValue; i < short.MaxValue; i++)
        {
            foreach (long mul in new long[]
            {
                SECOND,
                HOUR,
                DAY
            }

            )
            {
                long l1 = (long)(i) * mul;
                Lucene90CompressingStoredFieldsWriter.WriteTLong(@out, l1);
                @in.Reset(buffer, 0, @out.GetPosition());
                long l2 = Lucene90CompressingStoredFieldsReader.ReadTLong(@in);
                AssertTrue(@in.Eof());
                AssertEquals(l1, l2);
                // check that compression actually works
                if (i >= -16 && i <= 15)
                {
                    // single byte compression
                    AssertEquals(1, @out.GetPosition());
                }

                @out.Reset(buffer);
            }
        }

        // round-trip random values
        Random r = Random();
        for (int i = 0; i < 100000; i++)
        {
            int numBits = r.NextInt(65);
            long l1 = r.NextLong() & ((1L << numBits) - 1);
            switch (r.NextInt(4))
            {
                case 0:
                    l1 *= SECOND;
                    break;
                case 1:
                    l1 *= HOUR;
                    break;
                case 2:
                    l1 *= DAY;
                    break;
                default:
                    break;
            }

            Lucene90CompressingStoredFieldsWriter.WriteTLong(@out, l1);
            @in.Reset(buffer, 0, @out.GetPosition());
            long l2 = Lucene90CompressingStoredFieldsReader.ReadTLong(@in);
            AssertTrue(@in.Eof());
            AssertEquals(l1, l2);
            @out.Reset(buffer);
        }
    }

    /// <summary>
    /// writes some tiny segments with incomplete compressed blocks, and ensures merge recompresses
    /// them.
    /// </summary>
    public virtual void TestChunkCleanup()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMergePolicy(NoMergePolicy.INSTANCE);
        // we have to enforce certain things like maxDocsPerChunk to cause dirty chunks to be created
        // by this test.
        iwConf.SetCodec(CompressingCodec.RandomInstance(Random(), 4 * 1024, 4, false, 8));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwConf);
        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(iw);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document subdoc = new Lucene.Document.Document();
            subdoc.Add(new StoredField("text", "not very long at all"));
            iw.AddDocument(subdoc);
            // force flush
            Lucene.Index.DirectoryReader subir2 = DirectoryReader.OpenIfChanged(ir);
            AssertNotNull(subir2);
            ir.Dispose();
            ir = subir2;
            // examine dirty counts:
            foreach (LeafReaderContext leaf in subir2.Leaves())
            {
                CodecReader subsr = (CodecReader)(leaf.Reader());
                Lucene90CompressingStoredFieldsReader subreader = (Lucene90CompressingStoredFieldsReader)(subsr.GetFieldsReader());
                AssertTrue(subreader.GetNumDirtyDocs() > 0);
                // can't be gte the number of docs per chunk
                AssertTrue(subreader.GetNumDirtyDocs() < 100);
                AssertEquals(1, subreader.GetNumDirtyChunks());
            }
        }

        iw.GetConfig().SetMergePolicy(NewLogMergePolicy());
        iw.ForceMerge(1);
        // add a single doc and merge again
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StoredField("text", "not very long at all"));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        Lucene.Index.DirectoryReader ir2 = DirectoryReader.OpenIfChanged(ir);
        AssertNotNull(ir2);
        ir.Dispose();
        ir = ir2;
        CodecReader sr = (CodecReader)(GetOnlyLeafReader(ir));
        Lucene90CompressingStoredFieldsReader reader = (Lucene90CompressingStoredFieldsReader)(sr.GetFieldsReader());
        // at most 2: the 5 chunks from 5 doc segment will be collapsed into a single chunk
        AssertTrue(reader.GetNumDirtyChunks() <= 2);
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }
}