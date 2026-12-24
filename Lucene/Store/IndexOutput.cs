namespace Lucene.Store;

/// <summary>
/// <para>
/// A <see cref="DataOutput"/> for appending data to a file in a <see cref="Directory"/>.
/// </para>
/// <para>
/// Instances of this class are <b>not</b> thread-safe.
/// </para>
/// </summary>
/// <seealso cref="Directory"/>
/// <seealso cref="IndexInput"/>
public abstract class IndexOutput : DataOutput, IDisposable
{
    /// <summary>
    /// Full description of this output, e.g. which class such as <c>FSIndexOutput</c>, and the full
    /// path to the file
    /// </summary>
    private readonly string resourceDescription;
    /// <summary>
    /// Just the name part from <c>resourceDescription</c>
    /// </summary>
    private readonly string name;
    /// <summary>
    /// Sole constructor. resourceDescription should be non-null, opaque string describing this
    /// resource; it's returned from <see cref="ToString"/>.
    /// </summary>
    protected IndexOutput(string resourceDescription, string name)
    {
        if (resourceDescription == null)
        {
            throw new ArgumentException("resourceDescription must not be null");
        }

        this.resourceDescription = resourceDescription;
        this.name = name;
    }

    // TODO: can we somehow use this as the default resource description or something?
    /// <summary>
    /// Returns the name used to create this <c>IndexOutput</c>. This is especially useful when using
    /// <see cref="Directory.CreateTempOutput"/>.
    /// </summary>
    public virtual string GetName()
    {
        return name;
    }

    /// <summary>
    /// Closes this stream to further operations.
    /// </summary>
    public abstract void Dispose();
    /// <summary>
    /// Returns the current position in this file, where the next write will occur.
    /// </summary>
    public abstract long GetFilePointer();
    /// <summary>
    /// Returns the current checksum of bytes written so far
    /// </summary>
    public abstract long GetChecksum();
    public override string ToString()
    {
        return resourceDescription;
    }

    /// <summary>
    /// Aligns the current file pointer to multiples of <c>alignmentBytes</c> bytes to improve reads
    /// with mmap. This will write between 0 and <c>(alignmentBytes-1)</c> zero bytes using <c>WriteByte(byte)</c>.
    /// </summary>
    /// <param name="alignmentBytes">the alignment to which it should forward file pointer (must be a power of
    ///     2)</param>
    /// <returns>the new file pointer after alignment</returns>
    /// <seealso cref="AlignOffset(long, int)"/>
    public long AlignFilePointer(int alignmentBytes)
    {
        long offset = GetFilePointer(), alignedOffset = AlignOffset(offset, alignmentBytes);
        int count = (int)(alignedOffset - offset);
        for (int i = 0; i < count; i++)
        {
            WriteByte((byte)0);
        }

        return alignedOffset;
    }

    /// <summary>
    /// Aligns the given <c>offset</c> to multiples of <c>alignmentBytes</c> bytes by rounding up.
    /// The alignment must be a power of 2.
    /// </summary>
    public static long AlignOffset(long offset, int alignmentBytes)
    {
        if (offset < 0L)
        {
            throw new ArgumentException("Offset must be positive");
        }

        if (1 != Integer.BitCount(alignmentBytes) || alignmentBytes < 0)
        {
            throw new ArgumentException("Alignment must be a power of 2");
        }

        return checked(offset - 1L + alignmentBytes) & (-alignmentBytes);
    }
}
