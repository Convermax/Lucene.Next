namespace Lucene.Store;

public class FilterIndexOutput : Lucene.Store.IndexOutput
{
    /// <summary>
    /// Unwraps all FilterIndexOutputs until the first non-FilterIndexOutput IndexOutput instance and
    /// returns it
    /// </summary>
    public static Lucene.Store.IndexOutput Unwrap(Lucene.Store.IndexOutput @out)
    {
        while (@out is FilterIndexOutput fio)
        {
            @out = fio.@out;
        }

        return @out;
    }

    public readonly Lucene.Store.IndexOutput @out;
    /// <summary>
    /// Creates a FilterIndexOutput with a resource description, name, and wrapped delegate IndexOutput
    /// </summary>
    public FilterIndexOutput(string resourceDescription, string name, Lucene.Store.IndexOutput @out) : base(resourceDescription, name)
    {
        this.@out = @out;
    }

    /// <summary>
    /// Gets the delegate that was passed in on creation
    /// </summary>
    public Lucene.Store.IndexOutput GetDelegate()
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
