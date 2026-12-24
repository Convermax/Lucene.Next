namespace Lucene.Util.Packed;

/// <summary>
/// Efficient sequential read/write of packed integers.
/// </summary>
internal sealed class BulkOperationPacked2 : BulkOperationPacked
{
    public BulkOperationPacked2() : base(2)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 62; shift >= 0; shift -= 2)
            {
                values[valuesOffset++] = (int)((block >>> shift) & 3);
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 6) & 3;
            values[valuesOffset++] = (block >>> 4) & 3;
            values[valuesOffset++] = (block >>> 2) & 3;
            values[valuesOffset++] = block & 3;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 62; shift >= 0; shift -= 2)
            {
                values[valuesOffset++] = (block >>> shift) & 3;
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 6) & 3;
            values[valuesOffset++] = (block >>> 4) & 3;
            values[valuesOffset++] = (block >>> 2) & 3;
            values[valuesOffset++] = block & 3;
        }
    }
}
