using Lucene.Store;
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

namespace Lucene.Misc.Store;
public sealed class ByteWritesTrackingDirectoryWrapper : FilterDirectory
{
    private readonly AtomicInt64 flushedBytes = new AtomicInt64();
    private readonly AtomicInt64 mergedBytes = new AtomicInt64();
    public readonly bool trackTempOutput;
    public ByteWritesTrackingDirectoryWrapper(Lucene.Store.Directory @in) : this(@in, false)
    {
    }

    /// <summary>
    /// Constructor with option to track tempOutput
    /// </summary>
    /// <param name = "in">input Directory</param>
    /// <param name = "trackTempOutput">if true, will also track temporary outputs created by this directory</param>
    public ByteWritesTrackingDirectoryWrapper(Lucene.Store.Directory @in, bool trackTempOutput) : base(@in)
    {
        this.trackTempOutput = trackTempOutput;
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext ioContext)
    {
        Lucene.Store.IndexOutput output = @in.CreateOutput(name, ioContext);
        return CreateByteTrackingOutput(output, ioContext.DoContext());
    }

    public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext ioContext)
    {
        Lucene.Store.IndexOutput output = @in.CreateTempOutput(prefix, suffix, ioContext);
        return trackTempOutput ? CreateByteTrackingOutput(output, ioContext.DoContext()) : output;
    }

    private Lucene.Store.IndexOutput CreateByteTrackingOutput(Lucene.Store.IndexOutput output, IOContext.Context context)
    {
        switch (context)
        {
            case IOContext.Context.FLUSH:
                return new ByteTrackingIndexOutput(output, flushedBytes);
            case IOContext.Context.MERGE:
                return new ByteTrackingIndexOutput(output, mergedBytes);
            case IOContext.Context.DEFAULT:
            default:
                return output;
                break;
        }
    }

    public long GetFlushedBytes()
    {
        return flushedBytes.Get();
    }

    public long GetMergedBytes()
    {
        return mergedBytes.Get();
    }
}