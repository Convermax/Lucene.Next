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
public sealed class CharSequenceOutputs : Outputs<CharsRef>
{
    private static readonly CharsRef NO_OUTPUT = new CharsRef();
    private static readonly CharSequenceOutputs singleton = new CharSequenceOutputs();
    private CharSequenceOutputs()
    {
    }

    public static CharSequenceOutputs GetSingleton()
    {
        return singleton;
    }

    public override CharsRef Common(CharsRef output1, CharsRef output2)
    {
        if (Asserts.Enabled && !(output1 != null))
            throw new InvalidOperationException("output1!=null");
        if (Asserts.Enabled && !(output2 != null))
            throw new InvalidOperationException("output2!=null");
        int mismatchPos = DummyArrays.Mismatch(output1.chars, output1.offset, output1.offset + output1.length, output2.chars, output2.offset, output2.offset + output2.length);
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
            return new CharsRef(output1.chars, output1.offset, mismatchPos);
        }
    }

    public override CharsRef Subtract(CharsRef output, CharsRef inc)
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
            return new CharsRef(output.chars, output.offset + inc.length, output.length - inc.length);
        }
    }

    public override CharsRef Add(CharsRef prefix, CharsRef output)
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
            CharsRef result = new CharsRef(prefix.length + output.length);
            Array.Copy(prefix.chars, prefix.offset, result.chars, 0, prefix.length);
            Array.Copy(output.chars, output.offset, result.chars, prefix.length, output.length);
            result.length = prefix.length + output.length;
            return result;
        }
    }

    public override void Write(CharsRef prefix, Lucene.Store.DataOutput @out)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        @out.WriteVInt(prefix.length);
        // TODO: maybe UTF8?
        for (int idx = 0; idx < prefix.length; idx++)
        {
            @out.WriteVInt(prefix.chars[prefix.offset + idx]);
        }
    }

    public override CharsRef Read(Lucene.Store.DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len == 0)
        {
            return NO_OUTPUT;
        }
        else
        {
            CharsRef output = new CharsRef(len);
            for (int idx = 0; idx < len; idx++)
            {
                output.chars[idx] = (char)(@in.ReadVInt());
            }

            output.length = len;
            return output;
        }
    }

    public override void SkipOutput(Lucene.Store.DataInput @in)
    {
        int len = @in.ReadVInt();
        for (int idx = 0; idx < len; idx++)
        {
            @in.ReadVInt();
        }
    }

    public override CharsRef GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(CharsRef output)
    {
        return output.ToString();
    }

    private static readonly long BASE_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(NO_OUTPUT);
    public override long RamBytesUsed(CharsRef output)
    {
        return BASE_NUM_BYTES + RamUsageEstimator.SizeOf(output.chars);
    }
}