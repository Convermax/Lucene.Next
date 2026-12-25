using Lucene.Store;

namespace Lucene.Util.Fst;

internal sealed class GrowableByteArrayDataOutput : DataOutput, IAccountable
{
    private static readonly long BaseRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(GrowableByteArrayDataOutput));
    private static readonly int InitialSize = 1 << 8;
    // holds an initial size of 256 bytes. this byte array will only grow, but not shrink
    private byte[] bytes = new byte[InitialSize];
    private int nextWrite;
    public override void WriteByte(byte b)
    {
        EnsureCapacity(1);
        bytes[nextWrite++] = b;
    }

    public override void WriteBytes(byte[] b, int offset, int len)
    {
        if (len == 0)
        {
            return;
        }

        EnsureCapacity(len);
        Array.Copy(b, offset, bytes, nextWrite, len);
        nextWrite += len;
    }

    /// <summary>
    /// Gets or sets the position of the byte[], increasing the capacity if needed
    /// </summary>
    public int Position
    {
        get => nextWrite;
        set
        {
            if (Asserts.Enabled && !(value >= 0))
                throw new InvalidOperationException("newLen>=0");
            if (value > nextWrite)
            {
                EnsureCapacity(value - nextWrite);
            }

            nextWrite = value;
        }
    }

    public byte[] Bytes => bytes;

    /// <summary>
    /// Ensure we can write additional capacityToWrite bytes.
    /// </summary>
    /// <param name = "capacityToWrite">the additional bytes to write</param>
    private void EnsureCapacity(int capacityToWrite)
    {
        if (Asserts.Enabled && !(capacityToWrite > 0))
            throw new InvalidOperationException("capacityToWrite>0");
        bytes = ArrayUtil.Grow(bytes, nextWrite + capacityToWrite);
    }

    /// <summary>
    /// Writes all of our bytes to the target <see cref="DataOutput"/>.
    /// </summary>
    public void WriteTo(DataOutput @out)
    {
        @out.WriteBytes(bytes, 0, nextWrite);
    }

    /// <summary>
    /// Copies bytes from this store to a target byte array.
    /// </summary>
    public void WriteTo(int srcOffset, byte[] dest, int destOffset, int len)
    {
        if (Asserts.Enabled && !(srcOffset + len <= nextWrite))
            throw new InvalidOperationException("srcOffset+len<=nextWrite");
        Array.Copy(bytes, srcOffset, dest, destOffset, len);
    }

    public long RamBytesUsed => BaseRamBytesUsed + RamUsageEstimator.SizeOf(bytes);
}
