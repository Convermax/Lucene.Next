using Lucene.Store;

namespace Lucene.Util.Packed;

internal sealed class PackedReaderIterator : PackedInts.ReaderIteratorImpl
{
    internal readonly int packedIntsVersion;
    internal readonly PackedInts.Format format;
    internal readonly BulkOperation bulkOperation;
    internal readonly byte[] nextBlocks;
    internal readonly LongsRef nextValues;
    internal readonly int iterations;
    internal int position;
    internal PackedReaderIterator(PackedInts.Format format, int packedIntsVersion, int valueCount, int bitsPerValue, DataInput @in, int mem) : base(valueCount, bitsPerValue, @in)
    {
        this.format = format;
        this.packedIntsVersion = packedIntsVersion;
        bulkOperation = BulkOperation.Of(format, bitsPerValue);
        iterations = bulkOperation.ComputeIterations(valueCount, mem);
        if (Asserts.Enabled && !(valueCount == 0 || iterations > 0))
            throw new InvalidOperationException("valueCount==0||iterations>0");
        nextBlocks = new byte[iterations * bulkOperation.ByteBlockCount];
        nextValues = new LongsRef(new long[iterations * bulkOperation.ByteValueCount], 0, 0);
        nextValues.Offset = nextValues.Longs.Length;
        position = -1;
    }

    public override LongsRef Next(int count)
    {
        if (Asserts.Enabled && !(nextValues.Length >= 0))
            throw new InvalidOperationException("nextValues.length>=0");
        if (Asserts.Enabled && !(count > 0))
            throw new InvalidOperationException("count>0");
        if (Asserts.Enabled && !(nextValues.Offset + nextValues.Length <= nextValues.Longs.Length))
            throw new InvalidOperationException("nextValues.offset+nextValues.length<=nextValues.longs.length");
        nextValues.Offset += nextValues.Length;
        int remaining = valueCount - position - 1;
        if (remaining <= 0)
        {
            throw new EndOfStreamException();
        }

        count = Math.Min(remaining, count);
        if (nextValues.Offset == nextValues.Longs.Length)
        {
            long remainingBlocks = format.GetByteCount(packedIntsVersion, remaining, bitsPerValue);
            int blocksToRead = (int)Math.Min(remainingBlocks, nextBlocks.Length);
            @in.ReadBytes(nextBlocks, 0, blocksToRead);
            if (blocksToRead < nextBlocks.Length)
            {
                Arrays.Fill(nextBlocks, blocksToRead, nextBlocks.Length, (byte)0);
            }

            bulkOperation.Decode(nextBlocks, 0, nextValues.Longs, 0, iterations);
            nextValues.Offset = 0;
        }

        nextValues.Length = Math.Min(nextValues.Longs.Length - nextValues.Offset, count);
        position += nextValues.Length;
        return nextValues;
    }

    public override int Ord => position;
}
