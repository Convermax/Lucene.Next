namespace Lucene.Util.Packed;

/// <summary>
/// Efficient sequential read/write of packed integers.
/// </summary>
internal sealed class BulkOperationPacked1 : BulkOperationPacked
{
    public BulkOperationPacked1() : base(1)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 63; shift >= 0; shift -= 1)
            {
                values[valuesOffset++] = (int)((block >>> shift) & 1);
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 7) & 1;
            values[valuesOffset++] = (block >>> 6) & 1;
            values[valuesOffset++] = (block >>> 5) & 1;
            values[valuesOffset++] = (block >>> 4) & 1;
            values[valuesOffset++] = (block >>> 3) & 1;
            values[valuesOffset++] = (block >>> 2) & 1;
            values[valuesOffset++] = (block >>> 1) & 1;
            values[valuesOffset++] = block & 1;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 63; shift >= 0; shift -= 1)
            {
                values[valuesOffset++] = (block >>> shift) & 1L;
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 7) & 1L;
            values[valuesOffset++] = (block >>> 6) & 1L;
            values[valuesOffset++] = (block >>> 5) & 1L;
            values[valuesOffset++] = (block >>> 4) & 1L;
            values[valuesOffset++] = (block >>> 3) & 1L;
            values[valuesOffset++] = (block >>> 2) & 1L;
            values[valuesOffset++] = (block >>> 1) & 1L;
            values[valuesOffset++] = block & 1L;
        }
    }
}
