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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Fst;
public sealed class PositiveIntOutputs : Outputs<long>
{
    private static readonly long NO_OUTPUT = 0;
    private static readonly PositiveIntOutputs singleton = new PositiveIntOutputs();
    private PositiveIntOutputs()
    {
    }

    public static PositiveIntOutputs GetSingleton()
    {
        return singleton;
    }

    public override long Common(long output1, long output2)
    {
        if (!(Valid(output1)))
            throw new InvalidOperationException();
        if (!(Valid(output2)))
            throw new InvalidOperationException();
        if (output1 == NO_OUTPUT || output2 == NO_OUTPUT)
        {
            return NO_OUTPUT;
        }
        else
        {
            if (!(output1 > 0))
                throw new InvalidOperationException();
            if (!(output2 > 0))
                throw new InvalidOperationException();
            return Math.Min(output1, output2);
        }
    }

    public override long Subtract(long output, long inc)
    {
        if (!(Valid(output)))
            throw new InvalidOperationException();
        if (!(Valid(inc)))
            throw new InvalidOperationException();
        if (!(output >= inc))
            throw new InvalidOperationException();
        if (inc == NO_OUTPUT)
        {
            return output;
        }
        else if (output.Equals(inc))
        {
            return NO_OUTPUT;
        }
        else
        {
            return output - inc;
        }
    }

    public override long Add(long prefix, long output)
    {
        if (!(Valid(prefix)))
            throw new InvalidOperationException();
        if (!(Valid(output)))
            throw new InvalidOperationException();
        if (prefix == NO_OUTPUT)
        {
            return output;
        }
        else if (output == NO_OUTPUT)
        {
            return prefix;
        }
        else
        {
            return prefix + output;
        }
    }

    public override void Write(long output, Org.Apache.Lucene.Store.DataOutput @out)
    {
        if (!(Valid(output)))
            throw new InvalidOperationException();
        @out.WriteVLong(output);
    }

    public override long Read(Org.Apache.Lucene.Store.DataInput @in)
    {
        long v = @in.ReadVLong();
        if (v == 0)
        {
            return NO_OUTPUT;
        }
        else
        {
            return v;
        }
    }

    private bool Valid(long o)
    {
        if (!(o != null))
            throw new InvalidOperationException();
        if (!(o == NO_OUTPUT || o > 0))
            throw new InvalidOperationException("o=" + o);
        return true;
    }

    public override long GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(long output)
    {
        return output.ToString();
    }

    public override string ToString()
    {
        return "PositiveIntOutputs";
    }

    public override long RamBytesUsed(long output)
    {
        return RamUsageEstimator.SizeOf(output);
    }
}