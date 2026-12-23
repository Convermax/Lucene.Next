using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Codecs.Compressing;
public abstract class Decompressor : ICloneable
{
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected Decompressor()
    {
    }

    /// <summary>
    /// Decompress bytes that were stored between offsets <code>offset</code> and <code>offset+length
    /// </code> in the original stream from the compressed stream <code>in</code> to <code>bytes</code>
    /// . After returning, the length of <code>bytes</code> (<code>bytes.length</code>) must be equal
    /// to <code>length</code>. Implementations of this method are free to resize <code>bytes</code>
    /// depending on their needs.
    /// </summary>
    /// <param name = "in">the input that stores the compressed stream</param>
    /// <param name = "originalLength">the length of the original data (before compression)</param>
    /// <param name = "offset">bytes before this offset do not need to be decompressed</param>
    /// <param name = "length">bytes after <code>offset+length</code> do not need to be decompressed</param>
    /// <param name = "bytes">a {@link BytesRef} where to store the decompressed data</param>
    public abstract void Decompress(Lucene.Store.DataInput @in, int originalLength, int offset, int length, BytesRef bytes);

    /// <summary>
    /// Decompresses bytes, optionally reusing state from a previous successful decompression of the
    /// same compressed block.
    /// </summary>
    public virtual void Decompress(Lucene.Store.DataInput @in, int originalLength, int offset, int length, BytesRef bytes, bool reuseIfPossible)
    {
        Decompress(@in, originalLength, offset, length, bytes);
    }

    public abstract Decompressor Clone();
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}