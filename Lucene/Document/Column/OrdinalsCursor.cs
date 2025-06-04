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
public abstract class OrdinalsCursor
{
    private readonly int size;
    /// <summary>
    /// Creates a cursor that will produce exactly {@code size} ordinals, one per batch-local doc-id in
    /// {@code [0, size)}.
    /// </summary>
    protected OrdinalsCursor(int size)
    {
        this.size = size;
    }

    /// <summary>
    /// Total number of ordinals this cursor will produce.
    /// </summary>
    public int Size()
    {
        return size;
    }

    /// <summary>
    /// Returns the next ordinal. Must not be called more than {@link #size()} times.
    /// 
    /// <p>The returned value must be in {@code [0, dictionary.length)} where {@code dictionary} is the
    /// enclosing column's dictionary. The indexing path validates this on every call and throws {@link
    /// IllegalArgumentException} on violation.
    /// </summary>
    public abstract int NextOrd();
}