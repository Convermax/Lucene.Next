namespace Lucene.Store;

/// <summary>
/// IndexOutput implementation that delegates calls to another directory. This class can be used to
/// add limitations on top of an existing <see cref="IndexOutput"/> implementation such as <see cref="ByteBuffersIndexOutput"/> or to add additional sanity checks for tests. However, if you plan to
/// write your own <see cref="IndexOutput"/> implementation, you should consider extending directly <see cref="IndexOutput"/> or <see cref="DataOutput"/> rather than try to reuse functionality of existing <see cref="IndexOutput"/>s by extending this class.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class FilterIndexOutput : IndexOutput
{
    /// <summary>
    /// Unwraps all FilterIndexOutputs until the first non-FilterIndexOutput IndexOutput instance and
    /// returns it
    /// </summary>
    public static IndexOutput Unwrap(IndexOutput @out)
    {
        while (@out is FilterIndexOutput fio)
        {
            @out = fio.@out;
        }

        return @out;
    }

    protected internal readonly IndexOutput @out;
    /// <summary>
    /// Creates a FilterIndexOutput with a resource description, name, and wrapped delegate IndexOutput
    /// </summary>
    protected internal FilterIndexOutput(string resourceDescription, string name, IndexOutput @out) : base(resourceDescription, name)
    {
        this.@out = @out;
    }

    /// <summary>
    /// Gets the delegate that was passed in on creation
    /// </summary>
    public IndexOutput GetDelegate()
    {
        return @out;
    }

    public override void Dispose()
    {
        @out.Dispose();
    }

    public override long GetFilePointer()
    {
        return @out.GetFilePointer();
    }

    public override long GetChecksum()
    {
        return @out.GetChecksum();
    }

    public override void WriteByte(byte b)
    {
        @out.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        @out.WriteBytes(b, offset, length);
    }
}
