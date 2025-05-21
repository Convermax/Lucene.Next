using Org.Apache.Lucene.Store;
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
public interface BlockEncoder
{
    /// <summary>
    /// Encodes all the bytes of one block in a single operation. The encoding is per block.
    /// </summary>
    /// <param name = "blockBytes">The input block bytes to read.</param>
    /// <param name = "length">The number of bytes to read from the input.</param>
    /// <returns>The encoded block bytes.</returns>
    /// <exception cref = "IOException">If an encoding error occurs.</exception>
    WritableBytes Encode(Org.Apache.Lucene.Store.DataInput blockBytes, long length);
    /// <summary>
    /// Writable byte buffer.
    /// </summary>
    public interface WritableBytes
    {
        /// <summary>
        /// Gets the number of bytes.
        /// </summary>
        long Size();
        /// <summary>
        /// Writes the bytes to the provided {@link DataOutput}.
        /// </summary>
        void WriteTo(Org.Apache.Lucene.Store.DataOutput dataOutput);
    }
}