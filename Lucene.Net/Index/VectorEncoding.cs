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

namespace Org.Apache.Lucene.Index;
public enum VectorEncoding
{
    /// <summary>
    /// Encodes vector using 8 bits of precision per sample. Values provided with higher precision (eg:
    /// queries provided as float) *must* be in the range [-128, 127]. NOTE: this can enable
    /// significant storage savings and faster searches, at the cost of some possible loss of
    /// precision.
    /// </summary>
     // /**
    //  * Encodes vector using 8 bits of precision per sample. Values provided with higher precision (eg:
    //  * queries provided as float) *must* be in the range [-128, 127]. NOTE: this can enable
    //  * significant storage savings and faster searches, at the cost of some possible loss of
    //  * precision.
    //  */
    // BYTE(1)
    BYTE,
    /// <summary>
    /// Encodes vector using 32 bits of precision per sample in IEEE floating point format.
    /// </summary>
     // /**
    //  * Encodes vector using 32 bits of precision per sample in IEEE floating point format.
    //  */
    // FLOAT32(4)
    FLOAT32
// --------------------
// TODO enum body members
// /**
//  * The number of bytes required to encode a scalar in this format. A vector will nominally require
//  * dimension * byteSize bytes of storage.
//  */
// public final int byteSize;
// VectorEncoding(int byteSize) {
//     this.byteSize = byteSize;
// }
// --------------------
}