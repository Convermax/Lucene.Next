using Lucene.Codecs;
using Lucene.Store;

namespace Lucene.Util.Bkd;

/// <summary>
/// Writes points to disk in a fixed-with format.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class OfflinePointWriter : IPointWriter
{
    internal readonly Directory tempDir;
    public readonly IndexOutput @out;
    public readonly string name;
    internal readonly BKDConfig config;
    internal long count;
    private bool closed;
    internal readonly long expectedCount;
    /// <summary>
    /// Create a new writer with an unknown number of incoming points
    /// </summary>
    public OfflinePointWriter(BKDConfig config, Directory tempDir, string tempFileNamePrefix, string desc, long expectedCount)
    {
        this.@out = tempDir.CreateTempOutput(tempFileNamePrefix, "bkd_" + desc, IOContext.Default);
        this.name = @out.GetName();
        this.tempDir = tempDir;
        this.config = config;
        this.expectedCount = expectedCount;
    }

    public void Append(byte[] packedValue, int docID)
    {
        if (Asserts.Enabled && !(closed == false))
            throw new InvalidOperationException("Point writer is already closed");
        if (Asserts.Enabled && !(packedValue.Length == config.PackedBytesLength()))
            throw new InvalidOperationException("[packedValue] must have length [" + config.PackedBytesLength() + "] but was [" + packedValue.Length + "]");
        @out.WriteBytes(packedValue, 0, packedValue.Length);
        // write bytes in big-endian order for comparing in lexicographically order
        @out.WriteInt(Integer.ReverseBytes(docID));
        count++;
        if (Asserts.Enabled && !(expectedCount == 0 || count <= expectedCount))
            throw new InvalidOperationException("expectedCount=" + expectedCount + " vs count=" + count);
    }

    public void Append(IPointValue pointValue)
    {
        if (Asserts.Enabled && !(closed == false))
            throw new InvalidOperationException("Point writer is already closed");
        BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
        if (Asserts.Enabled && !(packedValueDocID.length == config.BytesPerDoc()))
            throw new InvalidOperationException("[packedValue and docID] must have length [" + config.BytesPerDoc() + "] but was [" + packedValueDocID.length + "]");
        @out.WriteBytes(packedValueDocID.bytes, packedValueDocID.offset, packedValueDocID.length);
        count++;
        if (Asserts.Enabled && !(expectedCount == 0 || count <= expectedCount))
            throw new InvalidOperationException("expectedCount=" + expectedCount + " vs count=" + count);
    }

    public IPointReader GetReader(long start, long length)
    {
        byte[] buffer = new byte[config.BytesPerDoc()];
        return GetReader(start, length, buffer);
    }

    internal OfflinePointReader GetReader(long start, long length, byte[] reusableBuffer)
    {
        if (Asserts.Enabled && !closed)
            throw new InvalidOperationException("point writer is still open and trying to get a reader");
        if (Asserts.Enabled && !(start + length <= count))
            throw new InvalidOperationException("start=" + start + " length=" + length + " count=" + count);
        if (Asserts.Enabled && !(expectedCount == 0 || count == expectedCount))
            throw new InvalidOperationException("expectedCount==0||count==expectedCount");
        return new OfflinePointReader(config, tempDir, name, start, length, reusableBuffer);
    }

    public long Count()
    {
        return count;
    }

    public void Dispose()
    {
        if (closed == false)
        {
            try
            {
                CodecUtil.WriteFooter(@out);
            }
            finally
            {
                @out.Dispose();
                closed = true;
            }
        }
    }

    public void Destroy()
    {
        tempDir.DeleteFile(name);
    }

    public override string ToString()
    {
        return "OfflinePointWriter(count=" + count + " tempFileName=" + name + ")";
    }
}
