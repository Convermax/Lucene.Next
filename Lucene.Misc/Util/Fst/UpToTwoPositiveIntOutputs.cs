using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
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

namespace Lucene.Misc.Util.Fst;
public sealed class UpToTwoPositiveIntOutputs : Outputs<object>
{
    /// <summary>
    /// Holds two long outputs.
    /// </summary>
    public record TwoLongs(long first, long second): ValidatedRecord
    {
        protected override void Validate()
        {
            if (Asserts.Enabled && !(first >= 0))
                throw new InvalidOperationException("first>=0");
            if (Asserts.Enabled && !(second >= 0))
                throw new InvalidOperationException("second>=0");
        }
    }

    private static readonly long NO_OUTPUT = 0L;
    private static readonly object NO_OUTPUT_OBJ = NO_OUTPUT;
    private readonly bool doShare;
    private static readonly UpToTwoPositiveIntOutputs singletonShare = new UpToTwoPositiveIntOutputs(true);
    private static readonly UpToTwoPositiveIntOutputs singletonNoShare = new UpToTwoPositiveIntOutputs(false);
    private UpToTwoPositiveIntOutputs(bool doShare)
    {
        this.doShare = doShare;
    }

    public static UpToTwoPositiveIntOutputs GetSingleton(bool doShare)
    {
        return doShare ? singletonShare : singletonNoShare;
    }

    public long Get(long v)
    {
        if (v == 0)
        {
            return NO_OUTPUT;
        }
        else
        {
            return v;
        }
    }

    public TwoLongs Get(long first, long second)
    {
        return new TwoLongs(first, second);
    }

    public override object Common(object _output1, object _output2)
    {
        if (Asserts.Enabled && !(Valid(_output1, false)))
            throw new InvalidOperationException("Valid(_output1,false)");
        if (Asserts.Enabled && !(Valid(_output2, false)))
            throw new InvalidOperationException("Valid(_output2,false)");
        long output1 = (long)(_output1);
        long output2 = (long)(_output2);
        if (output1 == NO_OUTPUT || output2 == NO_OUTPUT)
        {
            return NO_OUTPUT_OBJ;
        }
        else if (doShare)
        {
            if (Asserts.Enabled && !(output1 > 0))
                throw new InvalidOperationException("output1>0");
            if (Asserts.Enabled && !(output2 > 0))
                throw new InvalidOperationException("output2>0");
            return Math.Min(output1, output2);
        }
        else if (output1.Equals(output2))
        {
            return _output1;
        }
        else
        {
            return NO_OUTPUT_OBJ;
        }
    }

    public override object Subtract(object _output, object _inc)
    {
        if (Asserts.Enabled && !(Valid(_output, false)))
            throw new InvalidOperationException("Valid(_output,false)");
        if (Asserts.Enabled && !(Valid(_inc, false)))
            throw new InvalidOperationException("Valid(_inc,false)");
        long output = (long)(_output);
        long inc = (long)(_inc);
        if (Asserts.Enabled && !(output >= inc))
            throw new InvalidOperationException("output>=inc");
        if (inc == NO_OUTPUT)
        {
            return _output;
        }
        else if (output.Equals(inc))
        {
            return NO_OUTPUT_OBJ;
        }
        else
        {
            return output - inc;
        }
    }

    public override object Add(object _prefix, object _output)
    {
        if (Asserts.Enabled && !(Valid(_prefix, false)))
            throw new InvalidOperationException("Valid(_prefix,false)");
        if (Asserts.Enabled && !(Valid(_output, true)))
            throw new InvalidOperationException("Valid(_output,true)");
        long prefix = (long)(_prefix);
        if (_output is long)
        {
            long output = (long)(_output);
            if (prefix == NO_OUTPUT)
            {
                return _output;
            }
            else if (output == NO_OUTPUT)
            {
                return _prefix;
            }
            else
            {
                return prefix + output;
            }
        }
        else
        {
            TwoLongs output = (TwoLongs)(_output);
            long v = prefix;
            return new TwoLongs(output.first + v, output.second + v);
        }
    }

    public override void Write(object _output, Lucene.Store.DataOutput @out)
    {
        if (Asserts.Enabled && !(Valid(_output, true)))
            throw new InvalidOperationException("Valid(_output,true)");
        if (_output is long)
        {
            long output = (long)(_output);
            @out.WriteVLong(output << 1);
        }
        else
        {
            TwoLongs output = (TwoLongs)(_output);
            @out.WriteVLong((output.first << 1) | 1);
            @out.WriteVLong(output.second);
        }
    }

    public override object Read(Lucene.Store.DataInput @in)
    {
        long code = @in.ReadVLong();
        if ((code & 1) == 0)
        {
            // single long
            long v = code >>> 1;
            if (v == 0)
            {
                return NO_OUTPUT_OBJ;
            }
            else
            {
                return v;
            }
        }
        else
        {
            // two longs
            long first = code >>> 1;
            long second = @in.ReadVLong();
            return new TwoLongs(first, second);
        }
    }

    private bool Valid(long o)
    {
        if (Asserts.Enabled && !(o != null))
            throw new InvalidOperationException("o!=null");
        if (Asserts.Enabled && !(o is long))
            throw new InvalidOperationException("oislong");
        if (Asserts.Enabled && !(o == NO_OUTPUT || o > 0))
            throw new InvalidOperationException("o==NO_OUTPUT||o>0");
        return true;
    }

    // Used only by assert
    private bool Valid(object _o, bool allowDouble)
    {
        if (!allowDouble)
        {
            if (Asserts.Enabled && !(_o is long))
                throw new InvalidOperationException("_oislong");
            return Valid((long)(_o));
        }
        else if (_o is TwoLongs)
        {
            return true;
        }
        else
        {
            return Valid((long)(_o));
        }
    }

    public override object GetNoOutput()
    {
        return NO_OUTPUT_OBJ;
    }

    public override string OutputToString(object output)
    {
        return output.ToString();
    }

    public override object Merge(object first, object second)
    {
        if (Asserts.Enabled && !(Valid(first, false)))
            throw new InvalidOperationException("Valid(first,false)");
        if (Asserts.Enabled && !(Valid(second, false)))
            throw new InvalidOperationException("Valid(second,false)");
        return new TwoLongs((long)(first), (long)(second));
    }

    private static readonly long TWO_LONGS_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(new TwoLongs(0, 0));
    public override long RamBytesUsed(object o)
    {
        if (o is long)
        {
            return RamUsageEstimator.SizeOf((long)(o));
        }
        else
        {
            if (Asserts.Enabled && !(o is TwoLongs))
                throw new InvalidOperationException("oisTwoLongs");
            return TWO_LONGS_NUM_BYTES;
        }
    }

    public long this[long v]
    {
        get
        {
            return Get(v);
        }
    }
}