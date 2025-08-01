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

namespace Lucene.Queries.Payloads;
public interface PayloadDecoder
{
    /// <summary>
    /// Compute a float value for the given payload
    /// </summary>
    public delegate float ComputePayloadFactor(BytesRef payload);
    /// <summary>
    /// A {@link PayloadDecoder} that interprets the bytes of a payload as a float
    /// </summary>
    internal static PayloadDecoder.ComputePayloadFactor FLOAT_DECODER = ((bytes) => bytes == null ? 1 : bytes.bytes[bytes.offset]);
}