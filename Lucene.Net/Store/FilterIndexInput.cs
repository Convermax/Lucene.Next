using Org.Apache.Lucene.Internal.Tests;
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
public class FilterIndexInput : IndexInput
{
    internal static readonly CopyOnWriteArrayList<Type> TEST_FILTER_INPUTS = new CopyOnWriteArrayList();
    static FilterIndexInput()
    {
        TestSecrets.SetFilterInputIndexAccess(TEST_FILTER_INPUTS.Add());
    }

    /// <summary>
    /// Unwraps all FilterIndexInputs until the first non-FilterIndexInput IndexInput instance and
    /// returns it
    /// </summary>
    public static IndexInput Unwrap(IndexInput @in)
    {
        while (@in is FilterIndexInput)
        {
            @in = ((FilterIndexInput)(@in)).@in;
        }

        return @in;
    }

    /// <summary>
    /// Unwraps all test FilterIndexInputs until the first non-test FilterIndexInput IndexInput
    /// instance and returns it
    /// </summary>
    public static IndexInput UnwrapOnlyTest(IndexInput @in)
    {
        while (@in is FilterIndexInput && TEST_FILTER_INPUTS.Contains(@in.GetType()))
        {
            @in = ((FilterIndexInput)(@in)).@in;
        }

        return @in;
    }

    protected readonly IndexInput @in;
    /// <summary>
    /// Creates a FilterIndexInput with a resource description and wrapped delegate IndexInput
    /// </summary>
    public FilterIndexInput(string resourceDescription, IndexInput @in) : base(resourceDescription)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Gets the delegate that was passed in on creation
    /// </summary>
    public virtual IndexInput GetDelegate()
    {
        return @in;
    }

    public override void Dispose()
    {
        @in.Dispose();
    }

    public override long GetFilePointer()
    {
        return @in.GetFilePointer();
    }

    public override void Seek(long pos)
    {
        @in.Seek(pos);
    }

    public override long Length()
    {
        return @in.Length();
    }

    public override IndexInput Slice(string sliceDescription, long offset, long length)
    {
        return @in.Slice(sliceDescription, offset, length);
    }

    public override byte ReadByte()
    {
        return @in.ReadByte();
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        @in.ReadBytes(b, offset, len);
    }
}