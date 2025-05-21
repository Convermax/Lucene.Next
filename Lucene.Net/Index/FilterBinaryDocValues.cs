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

namespace Org.Apache.Lucene.Index;
public abstract class FilterBinaryDocValues : BinaryDocValues
{
    /// <summary>
    /// Wrapped values
    /// </summary>
    protected readonly BinaryDocValues @in;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FilterBinaryDocValues(BinaryDocValues @in)
    {
        Objects.RequireNonNull(@in);
        this.@in = @in;
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextDoc()
    {
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        return @in.Advance(target);
    }

    public override bool AdvanceExact(int target)
    {
        return @in.AdvanceExact(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override BytesRef BinaryValue()
    {
        return @in.BinaryValue();
    }
}