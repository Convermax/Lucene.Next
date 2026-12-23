using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Document.Column;
/// <summary>
/// A values cursor over a dense {@link VectorColumn}. The cursor produces exactly {@link #size()}
/// vectors of {@link #dimension()} elements each, for consecutive batch-local doc-ids starting at 0.
/// Vectors are consumed one at a time with {@link #next()} or in bulk with {@link #fill}.
///
/// <p>The type parameter {@code T} is the vector array type: {@code float[]}, {@code short[]}
/// (float16 bits) or {@code byte[]}, matching the column's {@link VectorColumn} type parameter.
///
/// <p>Implementations must throw an exception if more than {@link #size()} vectors are consumed
/// across {@link #next()} and {@link #fill}.
/// </summary>
/// <param name = "<T>">the vector array type</param>
/// <remarks>@lucene.experimental</remarks>
public abstract class VectorValuesCursor<T>
{
    private readonly int size;
    private readonly int dimension;

    /// <summary>
    /// Creates a cursor that will produce exactly {@code size} vectors of {@code dimension} elements,
    /// one per batch-local doc-id in {@code [0, size)}. Both are fixed for the cursor's lifetime:
    /// {@code size} must equal the dense column's {@code numDocs} and {@code dimension} must equal the
    /// field type's {@code vectorDimension()}.
    ///
    /// <p>Lucene's internal indexing paths will not consume past {@code size} across {@link #next()}
    /// and {@link #fill}. Defensive throws on overrun are still encouraged to catch misuse from
    /// external callers.
    /// </summary>
    protected VectorValuesCursor(int size, int dimension)
    {
        if (size < 0)
        {
            throw new ArgumentException("size must be >= 0; got " + size);
        }

        if (dimension <= 0)
        {
            throw new ArgumentException("dimension must be > 0; got " + dimension);
        }

        this.size = size;
        this.dimension = dimension;
    }

    /// <summary>
    /// Total number of vectors this cursor will produce.
    /// </summary>
    public int Size()
    {
        return size;
    }

    /// <summary>
    /// Number of elements in each vector.
    /// </summary>
    public int Dimension()
    {
        return dimension;
    }

    /// <summary>
    /// Returns the next vector, which must have exactly {@link #dimension()} elements. The returned
    /// array may be reused by the cursor, so it is only valid until the next call to {@link #next()}
    /// or {@link #fill}. Must not be called more than {@link #size()} times.
    /// </summary>
    public abstract T Next();

    /// <summary>
    /// Bulk-fill the next {@code count} vectors into {@code dst}, advancing the cursor by {@code
    /// count}. The vectors are written in flat row-major order: {@code count * dimension()} elements
    /// starting at element {@code dstOffset}, so vector {@code i} occupies {@code [dstOffset + i *
    /// dimension(), dstOffset + (i + 1) * dimension())}. Combined {@link #next()} and {@code fill}
    /// calls must not consume more than {@link #size()} vectors.
    ///
    /// <p>The default implementation calls {@link #next()} in a loop, checks that each vector has
    /// {@link #dimension()} elements, and copies it with {@link System#arraycopy}. Override to provide
    /// a more efficient bulk fill, for example a single {@link System#arraycopy} from a flat backing
    /// array; such overrides take responsibility for every vector having {@link #dimension()}
    /// elements, since the indexing chain only validates the values written to {@code dst}.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if a vector returned by {@link #next()} does not have {@link
    /// #dimension()} elements</exception>
    public virtual void Fill(T dst, int dstOffset, int count)
    {
        for (int i = 0; i < count; i++)
        {
            T vector = Next();
            int length = ((Array)(object)vector).Length;
            if (length != dimension)
            {
                throw new ArgumentException("expected dimension " + dimension + " but got vector of length " + length);
            }

            Array.Copy((Array)(object)vector, 0, (Array)(object)dst, dstOffset + i * dimension, dimension);
        }
    }
}
