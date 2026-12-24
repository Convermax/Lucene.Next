using Lucene.Store;

namespace Lucene.Util.Fst;

public sealed class OffHeapFSTStore<T> : FSTReader
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(OffHeapFSTStore<T>));
    private readonly IndexInput @in;
    private readonly long offset;
    private readonly long numBytes;
    public OffHeapFSTStore(IndexInput @in, long offset, FST.FSTMetadata<T> metadata)
    {
        this.@in = @in;
        this.offset = offset;
        this.numBytes = metadata.numBytes;
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED;
    }

    public long Size()
    {
        return numBytes;
    }

    public FST.BytesReader GetReverseBytesReader()
    {
        try
        {
            return new ReverseRandomAccessReader(@in.RandomAccessSlice(offset, numBytes));
        }
        catch (System.IO.IOException e)
        {
            throw new Exception(nameof(IOException), e);
        }
    }

    public void WriteTo(Lucene.Store.DataOutput @out)
    {
        throw new NotSupportedException("writeToOutput operation is not supported for OffHeapFSTStore");
    }
}
