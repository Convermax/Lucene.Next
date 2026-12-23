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

namespace Lucene.Index;
/// <summary>
/// The numeric datatype of the vector values.
/// </summary>
// The numbers are Java's ordinals, the index files hold them. Java's field byteSize is a method, see below.
public enum VectorEncoding
{
    /// <summary>
    /// Encodes vector using 8 bits of precision per sample. Values provided with higher precision (eg:
    /// queries provided as float) *must* be in the range [-128, 127]. NOTE: this can enable
    /// significant storage savings and faster searches, at the cost of some possible loss of
    /// precision.
    /// </summary>
    BYTE,

    /// <summary>
    /// Encodes vector using 32 bits of precision per sample in IEEE floating point format.
    /// </summary>
    FLOAT32,

    /// <summary>
    /// Encodes vector using 16 bits of precision per sample in IEEE half-precision floating-point
    /// format.
    /// </summary>
    FLOAT16
}

public static class VectorEncodingUtils
{
    /// <summary>
    /// The number of bytes required to encode a scalar in this format. A vector will nominally require
    /// dimension * byteSize bytes of storage.
    /// </summary>
    public static int ByteSize(this VectorEncoding encoding)
    {
        return encoding switch
        {
            VectorEncoding.BYTE => 1,
            VectorEncoding.FLOAT32 => 4,
            VectorEncoding.FLOAT16 => 2,
        };
    }

    /// <summary>
    /// Returns true if this is a floating-point encoding ({@link #FLOAT32} or {@link #FLOAT16}).
    /// </summary>
    public static bool IsFloatingPoint(this VectorEncoding encoding)
    {
        return encoding == VectorEncoding.FLOAT32 || encoding == VectorEncoding.FLOAT16;
    }
}
