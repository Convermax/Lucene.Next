using Lucene.Internal.Tests;

namespace Lucene.Store;

/// <summary>
/// IndexInput implementation that delegates calls to another IndexInput. This class can be used to
/// add limitations on top of an existing <see cref="IndexInput"/> implementation or to add additional
/// sanity checks for tests. However, if you plan to write your own <see cref="IndexInput"/>
/// implementation, you should consider extending directly <see cref="IndexInput"/> or <see cref="DataInput"/>
/// rather than try to reuse functionality of existing <see cref="IndexInput"/>s by extending this class.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class FilterIndexInput : IndexInput
{
    internal static readonly CopyOnWriteArrayList<Type> TEST_FILTER_INPUTS = new CopyOnWriteArrayList<Type>();
    static FilterIndexInput()
    {
        TestSecrets.SetFilterInputIndexAccess(TEST_FILTER_INPUTS.Add);
    }

    /// <summary>
    /// Unwraps all FilterIndexInputs until the first non-FilterIndexInput IndexInput instance and
    /// returns it
    /// </summary>
    public static IndexInput Unwrap(IndexInput @in)
    {
        while (@in is FilterIndexInput fii)
        {
            @in = fii.@in;
        }

        return @in;
    }

    /// <summary>
    /// Unwraps all test FilterIndexInputs until the first non-test FilterIndexInput IndexInput
    /// instance and returns it
    /// </summary>
    public static IndexInput UnwrapOnlyTest(IndexInput @in)
    {
        while (@in is FilterIndexInput fii && TEST_FILTER_INPUTS.Contains(@in.GetType()))
        {
            @in = fii.@in;
        }

        return @in;
    }

    protected readonly IndexInput @in;
    /// <summary>
    /// Creates a FilterIndexInput with a resource description and wrapped delegate IndexInput
    /// </summary>
    public FilterIndexInput(string resourceDescription, IndexInput @in) : base(resourceDescription)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Gets the delegate that was passed in on creation
    /// </summary>
    public virtual IndexInput GetDelegate()
    {
        return @in;
    }

    public override void Dispose()
    {
        @in.Dispose();
    }

    public override long GetFilePointer()
    {
        return @in.GetFilePointer();
    }

    public override void Seek(long pos)
    {
        @in.Seek(pos);
    }

    public override long Length()
    {
        return @in.Length();
    }

    public override IndexInput Slice(string sliceDescription, long offset, long length)
    {
        return @in.Slice(sliceDescription, offset, length);
    }

    public override byte ReadByte()
    {
        return @in.ReadByte();
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        @in.ReadBytes(b, offset, len);
    }
}
