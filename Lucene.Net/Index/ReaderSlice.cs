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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public sealed class ReaderSlice
{
    /// <summary>
    /// Zero-length {@code ReaderSlice} array.
    /// </summary>
    public static readonly ReaderSlice[] EMPTY_ARRAY = new ReaderSlice[0];
    /// <summary>
    /// Document ID this slice starts from.
    /// </summary>
    public readonly int start;
    /// <summary>
    /// Number of documents in this slice.
    /// </summary>
    public readonly int length;
    /// <summary>
    /// Sub-reader index for this slice.
    /// </summary>
    public readonly int readerIndex;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public ReaderSlice(int start, int length, int readerIndex)
    {
        this.start = start;
        this.length = length;
        this.readerIndex = readerIndex;
    }

    public override string ToString()
    {
        return "slice start=" + start + " length=" + length + " readerIndex=" + readerIndex;
    }
}