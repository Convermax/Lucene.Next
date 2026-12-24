namespace Lucene.Util.Packed;

/// <summary>
/// Efficient sequential read/write of packed integers.
/// </summary>
internal sealed class BulkOperationPacked4 : BulkOperationPacked
{
    public BulkOperationPacked4() : base(4)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 60; shift >= 0; shift -= 4)
            {
                values[valuesOffset++] = (int)((block >>> shift) & 15);
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 4) & 15;
            values[valuesOffset++] = block & 15;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 60; shift >= 0; shift -= 4)
            {
                values[valuesOffset++] = (block >>> shift) & 15;
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 4) & 15;
            values[valuesOffset++] = block & 15;
        }
    }
}
