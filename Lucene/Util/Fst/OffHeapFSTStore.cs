using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// Provides off heap storage of finite state machine (FST), using underlying index input instead of
/// byte store on heap
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class OffHeapFSTStore<T> : IFSTReader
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
        catch (IOException e)
        {
            throw new Exception(nameof(IOException), e);
        }
    }

    public void WriteTo(DataOutput @out)
    {
        throw new NotSupportedException("writeToOutput operation is not supported for OffHeapFSTStore");
    }
}
