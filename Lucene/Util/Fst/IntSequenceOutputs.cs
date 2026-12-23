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

namespace Lucene.Util.Fst;
public sealed class IntSequenceOutputs : Outputs<IntsRef>
{
    private static readonly IntsRef NO_OUTPUT = new IntsRef();
    private static readonly IntSequenceOutputs singleton = new IntSequenceOutputs();
    private IntSequenceOutputs()
    {
    }

    public static IntSequenceOutputs GetSingleton()
    {
        return singleton;
    }

    public override IntsRef Common(IntsRef output1, IntsRef output2)
    {
        if (Asserts.Enabled && !(output1 != null))
            throw new InvalidOperationException("output1!=null");
        if (Asserts.Enabled && !(output2 != null))
            throw new InvalidOperationException("output2!=null");
        int mismatchPos = DummyArrays.Mismatch(output1.ints, output1.offset, output1.offset + output1.length, output2.ints, output2.offset, output2.offset + output2.length);
        if (mismatchPos == 0)
        {
            // no common prefix
            return NO_OUTPUT;
        }
        else if (mismatchPos == -1)
        {
            // exactly equals
            return output1;
        }
        else if (mismatchPos == output1.length)
        {
            // output1 is a prefix of output2
            return output1;
        }
        else if (mismatchPos == output2.length)
        {
            // output2 is a prefix of output1
            return output2;
        }
        else
        {
            return new IntsRef(output1.ints, output1.offset, mismatchPos);
        }
    }

    public override IntsRef Subtract(IntsRef output, IntsRef inc)
    {
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
        if (Asserts.Enabled && !(inc != null))
            throw new InvalidOperationException("inc!=null");
        if (inc == NO_OUTPUT)
        {
            // no prefix removed
            return output;
        }
        else if (inc.length == output.length)
        {
            // entire output removed
            return NO_OUTPUT;
        }
        else
        {
            if (Asserts.Enabled && !(inc.length < output.length))
                throw new InvalidOperationException("inc.length=" + inc.length + " vs output.length=" + output.length);
            if (Asserts.Enabled && !(inc.length > 0))
                throw new InvalidOperationException("inc.length>0");
            return new IntsRef(output.ints, output.offset + inc.length, output.length - inc.length);
        }
    }

    public override IntsRef Add(IntsRef prefix, IntsRef output)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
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
            if (Asserts.Enabled && !(prefix.length > 0))
                throw new InvalidOperationException("prefix.length>0");
            if (Asserts.Enabled && !(output.length > 0))
                throw new InvalidOperationException("output.length>0");
            IntsRef result = new IntsRef(prefix.length + output.length);
            Array.Copy(prefix.ints, prefix.offset, result.ints, 0, prefix.length);
            Array.Copy(output.ints, output.offset, result.ints, prefix.length, output.length);
            result.length = prefix.length + output.length;
            return result;
        }
    }

    public override void Write(IntsRef prefix, Lucene.Store.DataOutput @out)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        @out.WriteVInt(prefix.length);
        for (int idx = 0; idx < prefix.length; idx++)
        {
            @out.WriteVInt(prefix.ints[prefix.offset + idx]);
        }
    }

    public override IntsRef Read(Lucene.Store.DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len == 0)
        {
            return NO_OUTPUT;
        }
        else
        {
            IntsRef output = new IntsRef(len);
            for (int idx = 0; idx < len; idx++)
            {
                output.ints[idx] = @in.ReadVInt();
            }

            output.length = len;
            return output;
        }
    }

    public override void SkipOutput(Lucene.Store.DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len == 0)
        {
            return;
        }

        for (int idx = 0; idx < len; idx++)
        {
            @in.ReadVInt();
        }
    }

    public override IntsRef GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(IntsRef output)
    {
        return output.ToString();
    }

    private static readonly long BASE_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(NO_OUTPUT);
    public override long RamBytesUsed(IntsRef output)
    {
        return BASE_NUM_BYTES + RamUsageEstimator.SizeOf(output.ints);
    }

    public override string ToString()
    {
        return "IntSequenceOutputs";
    }
}