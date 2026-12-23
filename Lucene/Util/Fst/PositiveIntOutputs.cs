using Lucene.Store;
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
using Int64 = J2N.Numerics.Int64;
using System.Globalization;

namespace Lucene.Util.Fst;
public sealed class PositiveIntOutputs : Outputs<Int64>
{
    private static readonly long NO_OUTPUT = 0L;
    private static readonly PositiveIntOutputs singleton = new PositiveIntOutputs();
    private PositiveIntOutputs()
    {
    }

    public static PositiveIntOutputs GetSingleton()
    {
        return singleton;
    }

    public override Int64 Common(Int64 output1, Int64 output2)
    {
        if (Asserts.Enabled && !(Valid(output1)))
            throw new InvalidOperationException("Valid(output1)");
        if (Asserts.Enabled && !(Valid(output2)))
            throw new InvalidOperationException("Valid(output2)");
        if (output1 == NO_OUTPUT || output2 == NO_OUTPUT)
        {
            return NO_OUTPUT;
        }
        else
        {
            if (Asserts.Enabled && !(output1 > 0))
                throw new InvalidOperationException("output1>0");
            if (Asserts.Enabled && !(output2 > 0))
                throw new InvalidOperationException("output2>0");
            return Math.Min(output1, output2);
        }
    }

    public override Int64 Subtract(Int64 output, Int64 inc)
    {
        if (Asserts.Enabled && !(Valid(output)))
            throw new InvalidOperationException("Valid(output)");
        if (Asserts.Enabled && !(Valid(inc)))
            throw new InvalidOperationException("Valid(inc)");
        if (Asserts.Enabled && !(output >= inc))
            throw new InvalidOperationException("output>=inc");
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

    public override Int64 Add(Int64 prefix, Int64 output)
    {
        if (Asserts.Enabled && !(Valid(prefix)))
            throw new InvalidOperationException("Valid(prefix)");
        if (Asserts.Enabled && !(Valid(output)))
            throw new InvalidOperationException("Valid(output)");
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

    public override void Write(Int64 output, Lucene.Store.DataOutput @out)
    {
        if (Asserts.Enabled && !(Valid(output)))
            throw new InvalidOperationException("Valid(output)");
        @out.WriteVLong(output);
    }

    public override Int64 Read(Lucene.Store.DataInput @in)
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

    private bool Valid(Int64 o)
    {
        if (Asserts.Enabled && !(o != null))
            throw new InvalidOperationException("o!=null");
        if (Asserts.Enabled && !(o == NO_OUTPUT || o > 0))
            throw new InvalidOperationException("o=" + o);
        return true;
    }

    public override Int64 GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(Int64 output)
    {
        return output.ToString(CultureInfo.InvariantCulture);
    }

    public override string ToString()
    {
        return "PositiveIntOutputs";
    }

    public override long RamBytesUsed(Int64 output)
    {
        return RamUsageEstimator.SizeOf(output);
    }
}