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

namespace Org.Apache.Lucene.Store;
public class FilterIndexOutput : Org.Apache.Lucene.Store.IndexOutput
{
    /// <summary>
    /// Unwraps all FilterIndexOutputs until the first non-FilterIndexOutput IndexOutput instance and
    /// returns it
    /// </summary>
    public static Org.Apache.Lucene.Store.IndexOutput Unwrap(Org.Apache.Lucene.Store.IndexOutput @out)
    {
        while (@out is FilterIndexOutput)
        {
            @out = ((FilterIndexOutput)(@out)).@out;
        }

        return @out;
    }

    protected readonly Org.Apache.Lucene.Store.IndexOutput @out;
    /// <summary>
    /// Creates a FilterIndexOutput with a resource description, name, and wrapped delegate IndexOutput
    /// </summary>
    protected FilterIndexOutput(string resourceDescription, string name, Org.Apache.Lucene.Store.IndexOutput @out) : base(resourceDescription, name)
    {
        this.@out = @out;
    }

    /// <summary>
    /// Gets the delegate that was passed in on creation
    /// </summary>
    public Org.Apache.Lucene.Store.IndexOutput GetDelegate()
    {
        return @out;
    }

    public override void Dispose()
    {
        @out.Dispose();
    }

    public override long GetFilePointer()
    {
        return @out.GetFilePointer();
    }

    public override long GetChecksum()
    {
        return @out.GetChecksum();
    }

    public override void WriteByte(byte b)
    {
        @out.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        @out.WriteBytes(b, offset, length);
    }
}