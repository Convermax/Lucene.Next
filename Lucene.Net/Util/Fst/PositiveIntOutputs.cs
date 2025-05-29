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

namespace Org.Apache.Lucene.Util.Fst;
public sealed class PositiveIntOutputs : Outputs<long>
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

    public override long Common(long output1, long output2)
    {
        if (!(Valid(output1)))
            Debug.Fail("Valid(output1)");
        if (!(Valid(output2)))
            Debug.Fail("Valid(output2)");
        if (output1 == NO_OUTPUT || output2 == NO_OUTPUT)
        {
            return NO_OUTPUT;
        }
        else
        {
            if (!(output1 > 0))
                Debug.Fail("output1>0");
            if (!(output2 > 0))
                Debug.Fail("output2>0");
            return Math.Min(output1, output2);
        }
    }

    public override long Subtract(long output, long inc)
    {
        if (!(Valid(output)))
            Debug.Fail("Valid(output)");
        if (!(Valid(inc)))
            Debug.Fail("Valid(inc)");
        if (!(output >= inc))
            Debug.Fail("output>=inc");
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
            Debug.Fail("Valid(prefix)");
        if (!(Valid(output)))
            Debug.Fail("Valid(output)");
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
            Debug.Fail("Valid(output)");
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
            Debug.Fail("o!=null");
        if (!(o == NO_OUTPUT || o > 0))
            Debug.Fail("o=" + o);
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