using J2N;

namespace Lucene.Util.Packed;

internal sealed class PackedWriter : PackedInts.Writer
{
    internal bool finished;
    internal readonly PackedInts.Format format;
    internal readonly BulkOperation encoder;
    internal readonly byte[] nextBlocks;
    internal readonly long[] nextValues;
    internal readonly int iterations;
    internal int off;
    internal int written;
    internal PackedWriter(PackedInts.Format format, Lucene.Store.DataOutput @out, int valueCount, int bitsPerValue, int mem) : base(@out, valueCount, bitsPerValue)
    {
        this.format = format;
        encoder = BulkOperation.Of(format, bitsPerValue);
        iterations = encoder.ComputeIterations(valueCount, mem);
        nextBlocks = new byte[iterations * encoder.ByteBlockCount()];
        nextValues = new long[iterations * encoder.ByteValueCount()];
        off = 0;
        written = 0;
        finished = false;
    }

    public override PackedInts.Format GetFormat()
    {
        return format;
    }

    public override void Add(long v)
    {
        if (Asserts.Enabled && !(PackedInts.UnsignedBitsRequired(v) <= bitsPerValue))
            throw new InvalidOperationException("PackedInts.UnsignedBitsRequired(v)<=bitsPerValue");
        if (Asserts.Enabled && !(!finished))
            throw new InvalidOperationException("!finished");
        if (valueCount != -1 && written >= valueCount)
        {
            throw new System.IO.EndOfStreamException("Writing past end of stream");
        }

        nextValues[off++] = v;
        if (off == nextValues.Length)
        {
            Flush();
        }

        ++written;
    }

    public override void Finish()
    {
        if (Asserts.Enabled && !(!finished))
            throw new InvalidOperationException("!finished");
        if (valueCount != -1)
        {
            while (written < valueCount)
            {
                Add(0L);
            }
        }

        Flush();
        finished = true;
    }

    private void Flush()
    {
        encoder.Encode(nextValues, 0, nextBlocks, 0, iterations);
        int blockCount = (int)(format.ByteCount(PackedInts.VERSION_CURRENT, off, bitsPerValue));
        @out.WriteBytes(nextBlocks, blockCount);
        DummyArrays.Fill(nextValues, 0L);
        off = 0;
    }

    public override int Ord()
    {
        return written - 1;
    }
}
