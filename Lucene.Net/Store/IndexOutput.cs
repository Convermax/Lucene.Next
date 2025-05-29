using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
public abstract class IndexOutput : Org.Apache.Lucene.Store.DataOutput, IDisposable
{
    /// <summary>
    /// Full description of this output, e.g. which class such as {@code FSIndexOutput}, and the full
    /// path to the file
    /// </summary>
    private readonly string resourceDescription;
    /// <summary>
    /// Just the name part from {@code resourceDescription}
    /// </summary>
    private readonly string name;
    /// <summary>
    /// Sole constructor. resourceDescription should be non-null, opaque string describing this
    /// resource; it's returned from {@link #toString}.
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

    /// <summary>
    /// Returns the name used to create this {@code IndexOutput}. This is especially useful when using
    /// {@link Directory#createTempOutput}.
    /// </summary>
     // TODO: can we somehow use this as the default resource description or something?
    public virtual string GetName()
    {
        return name;
    }

    /// <summary>
    /// Closes this stream to further operations.
    /// </summary>
    public abstract virtual void Dispose();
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
    /// Aligns the current file pointer to multiples of {@code alignmentBytes} bytes to improve reads
    /// with mmap. This will write between 0 and {@code (alignmentBytes-1)} zero bytes using {@link
    /// #writeByte(byte)}.
    /// </summary>
    /// <param name = "alignmentBytes">the alignment to which it should forward file pointer (must be a power of
    ///     2)</param>
    /// <returns>the new file pointer after alignment</returns>
    /// <remarks>@see#alignOffset(long, int)</remarks>
    public long AlignFilePointer(int alignmentBytes)
    {
        long offset = GetFilePointer(), alignedOffset = AlignOffset(offset, alignmentBytes);
        int count = (int)((alignedOffset - offset));
        for (int i = 0; i < count; i++)
        {
            WriteByte((byte)(0));
        }

        return alignedOffset;
    }

    /// <summary>
    /// Aligns the given {@code offset} to multiples of {@code alignmentBytes} bytes by rounding up.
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

        return Math.AddExact(offset - 1L, alignmentBytes) & (-alignmentBytes);
    }
}