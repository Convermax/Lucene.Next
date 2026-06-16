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

namespace Lucene.Internal.Vectorization;
public interface DocValuesBulkDecodeSupport
{
    /// <summary>
    /// Decodes {@code count} byte-aligned packed values from {@code bytes} into {@code values}.
    /// </summary>
    /// <param name = "bytes">source bytes encoded like {@link LongValues} produced by packed {@code
    ///     DirectReader}</param>
    /// <param name = "bytesOffset">first byte to read</param>
    /// <param name = "bitsPerValue">number of bits per value, must be a multiple of 8</param>
    /// <param name = "values">destination values</param>
    /// <param name = "valuesOffset">first destination slot</param>
    /// <param name = "count">number of values to decode</param>
    void DecodeByteAligned(byte[] bytes, int bytesOffset, int bitsPerValue, long[] values, int valuesOffset, int count);
}