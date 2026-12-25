using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// Provides storage of finite state machine (FST), using byte array or byte store allocated on heap.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class OnHeapFSTStore : IFSTReader
{
    private static readonly long BaseRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(OnHeapFSTStore));
    /// <summary>
    /// A <see cref="ReadWriteDataOutput"/>, used during reading when the FST is very large (more than 1 GB).
    /// If the FST is less than 1 GB then bytesArray is set instead.
    /// </summary>
    private ReadWriteDataOutput dataOutput;
    /// <summary>
    /// Used at read time when the FST fits into a single byte[].
    /// </summary>
    private readonly byte[] bytesArray;
    public OnHeapFSTStore(int maxBlockBits, DataInput @in, long numBytes)
    {
        if (maxBlockBits < 1 || maxBlockBits > 30)
        {
            throw new ArgumentException("maxBlockBits should be 1 .. 30; got " + maxBlockBits);
        }

        if (numBytes > 1 << maxBlockBits)
        {
            // FST is big: we need multiple pages
            dataOutput = (ReadWriteDataOutput)FSTCompiler<object>.GetOnHeapReaderWriter(maxBlockBits);
            dataOutput.CopyBytes(@in, numBytes);
            dataOutput.Freeze();
            bytesArray = null;
        }
        else
        {
            // FST fits into a single block: use ByteArrayBytesStoreReader for less overhead
            bytesArray = new byte[(int)numBytes];
            @in.ReadBytes(bytesArray, 0, bytesArray.Length);
        }
    }

    public long RamBytesUsed
    {
        get
        {
            long size = BaseRamBytesUsed;
            if (bytesArray != null)
            {
                size += bytesArray.Length;
            }
            else
            {
                size += dataOutput.RamBytesUsed;
            }

            return size;
        }
    }

    public FST.BytesReader GetReverseBytesReader()
    {
        if (bytesArray != null)
        {
            return new ReverseBytesReader(bytesArray);
        }
        else
        {
            return dataOutput.GetReverseBytesReader();
        }
    }

    public void WriteTo(DataOutput @out)
    {
        if (dataOutput != null)
        {
            dataOutput.WriteTo(@out);
        }
        else
        {
            if (Asserts.Enabled && !(bytesArray != null))
                throw new InvalidOperationException("bytesArray!=null");
            @out.WriteBytes(bytesArray, 0, bytesArray.Length);
        }
    }
}
