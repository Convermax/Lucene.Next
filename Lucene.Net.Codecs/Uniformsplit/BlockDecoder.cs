using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public interface BlockDecoder
{
    /// <summary>
    /// Decodes all the bytes of one block in a single operation. The decoding is per block.
    /// </summary>
    /// <param name = "blockBytes">The input block bytes to read.</param>
    /// <param name = "length">The number of bytes to read from the input.</param>
    /// <returns>The decoded block bytes.</returns>
    /// <exception cref = "IOException">If a decoding error occurs.</exception>
     // TODO: this method could return a new interface ReadableBytes which
    // would provide the size and create PositionableDataInput (get/set position)
    // implemented by ByteArrayDataInput and ByteBuffersDataInput.
    // Big length could be supported (> int.MaxValue).
    BytesRef Decode(Org.Apache.Lucene.Store.DataInput blockBytes, long length);
}