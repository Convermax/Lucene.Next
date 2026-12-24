namespace Lucene.Util.Packed;

/// <summary>
/// Efficient sequential read/write of packed integers.
/// </summary>
internal sealed class BulkOperationPacked8 : BulkOperationPacked
{
    public BulkOperationPacked8() : base(8)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 56; shift >= 0; shift -= 8)
            {
                values[valuesOffset++] = (int)((block >>> shift) & 255);
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            values[valuesOffset++] = blocks[blocksOffset++] & 0xFF;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 56; shift >= 0; shift -= 8)
            {
                values[valuesOffset++] = (block >>> shift) & 255;
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            values[valuesOffset++] = blocks[blocksOffset++] & 0xFF;
        }
    }
}
