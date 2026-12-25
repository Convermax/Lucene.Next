namespace Lucene.Store;

/// <summary>
/// <para>
/// Random Access Index API. Unlike <see cref="IndexInput"/>, this has no concept of file position, all
/// reads are absolute. However, like <see cref="IndexInput"/>, it is only intended for use by a single
/// thread.
/// </para>
/// <para>
/// <b>Warning:</b> Casting an <see cref="IndexInput"/> directly to <c>RandomAccessInput</c> is not
/// supported, although implementations may implement this interface. The only supported way to
/// obtain a <c>RandomAccessInput</c> from an <see cref="IndexInput"/> is by calling <see cref="IndexInput.RandomAccessSlice(long, long)"/>, which always returns a <b>new</b> slice, independent
/// from the original input. Casting the original input may modify the state of the <see cref="IndexInput"/> when doing random accesses and needs to be avoided.
/// </para>
/// <para>
/// If any read goes beyond the end of the input, it will throw <see cref="EndOfStreamException"/>. If any read
/// throws an <see cref="IOException"/> (including <see cref="EndOfStreamException"/>), then the input may be left in an
/// undetermined state.
/// </para>
/// </summary>
public interface IRandomAccessInput
{
    /// <summary>
    /// The number of bytes in the file.
    /// </summary>
    long Length();
    /// <summary>
    /// Reads a byte at the given position in the file
    /// </summary>
    /// <seealso cref="DataInput.ReadByte"/>
    byte ReadByte(long pos);
    /// <summary>
    /// Reads a specified number of bytes starting at a given position into an array at the specified
    /// offset.
    /// </summary>
    /// <seealso cref="DataInput.ReadBytes(byte[], int, int)"/>
    void ReadBytes(long pos, byte[] bytes, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            bytes[offset + i] = ReadByte(pos + i);
        }
    }

    /// <summary>
    /// Reads a short (LE byte order) at the given position in the file
    /// </summary>
    /// <seealso cref="DataInput.ReadShort"/>
    /// <seealso cref="Lucene.Util.BitUtil.VH_LE_SHORT"/>
    short ReadShort(long pos);
    /// <summary>
    /// Reads an integer (LE byte order) at the given position in the file
    /// </summary>
    /// <seealso cref="DataInput.ReadInt"/>
    /// <seealso cref="Lucene.Util.BitUtil.VH_LE_INT"/>
    int ReadInt(long pos);
    /// <summary>
    /// Reads a long (LE byte order) at the given position in the file
    /// </summary>
    /// <seealso cref="DataInput.ReadLong"/>
    /// <seealso cref="Lucene.Util.BitUtil.VH_LE_LONG"/>
    long ReadLong(long pos);
    /// <summary>
    /// Prefetch data in the background.
    /// </summary>
    /// <seealso cref="IndexInput.Prefetch"/>
    bool Prefetch(long offset, long length)
    {
        return false;
    }

    /// <summary>
    /// Returns a hint whether all the contents of this input are resident in physical memory.
    /// </summary>
    /// <seealso cref="IndexInput.IsLoaded()"/>
    Optional<bool> IsLoaded()
    {
        return Optional<bool>.Empty();
    }
}
