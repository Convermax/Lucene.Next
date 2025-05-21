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

namespace Org.Apache.Lucene.Codecs.Compressing;
public abstract class Compressor : IDisposable
{
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected Compressor()
    {
    }

    /// <summary>
    /// Compress bytes into <code>out</code>. It is the responsibility of the compressor to add all
    /// necessary information so that a {@link Decompressor} will know when to stop decompressing bytes
    /// from the stream.
    /// </summary>
    public abstract void Compress(ByteBuffersDataInput buffersInput, Org.Apache.Lucene.Store.DataOutput @out);
    public abstract void Dispose();
}