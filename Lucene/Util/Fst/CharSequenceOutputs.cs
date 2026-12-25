using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// An FST <see cref="Outputs{T}"/> implementation where each output is a sequence of characters.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CharSequenceOutputs : Outputs<CharsRef>
{
    private static readonly CharsRef noOutput = new CharsRef();
    private static readonly CharSequenceOutputs singleton = new CharSequenceOutputs();
    private CharSequenceOutputs()
    {
    }

    public static CharSequenceOutputs Singleton => singleton;

    public override CharsRef Common(CharsRef output1, CharsRef output2)
    {
        if (Asserts.Enabled && !(output1 != null))
            throw new InvalidOperationException("output1!=null");
        if (Asserts.Enabled && !(output2 != null))
            throw new InvalidOperationException("output2!=null");
        int mismatchPos = Arrays.Mismatch(output1.Chars, output1.Offset, output1.Offset + output1.Length, output2.Chars, output2.Offset, output2.Offset + output2.Length);
        if (mismatchPos == 0)
        {
            // no common prefix
            return noOutput;
        }
        else if (mismatchPos == -1)
        {
            // exactly equals
            return output1;
        }
        else if (mismatchPos == output1.Length)
        {
            // output1 is a prefix of output2
            return output1;
        }
        else if (mismatchPos == output2.Length)
        {
            // output2 is a prefix of output1
            return output2;
        }
        else
        {
            return new CharsRef(output1.Chars, output1.Offset, mismatchPos);
        }
    }

    public override CharsRef Subtract(CharsRef output, CharsRef inc)
    {
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
        if (Asserts.Enabled && !(inc != null))
            throw new InvalidOperationException("inc!=null");
        if (inc == noOutput)
        {
            // no prefix removed
            return output;
        }
        else if (inc.Length == output.Length)
        {
            // entire output removed
            return noOutput;
        }
        else
        {
            if (Asserts.Enabled && !(inc.Length < output.Length))
                throw new InvalidOperationException("inc.length=" + inc.Length + " vs output.length=" + output.Length);
            if (Asserts.Enabled && !(inc.Length > 0))
                throw new InvalidOperationException("inc.length>0");
            return new CharsRef(output.Chars, output.Offset + inc.Length, output.Length - inc.Length);
        }
    }

    public override CharsRef Add(CharsRef prefix, CharsRef output)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
        if (prefix == noOutput)
        {
            return output;
        }
        else if (output == noOutput)
        {
            return prefix;
        }
        else
        {
            if (Asserts.Enabled && !(prefix.Length > 0))
                throw new InvalidOperationException("prefix.length>0");
            if (Asserts.Enabled && !(output.Length > 0))
                throw new InvalidOperationException("output.length>0");
            CharsRef result = new CharsRef(prefix.Length + output.Length);
            Array.Copy(prefix.Chars, prefix.Offset, result.Chars, 0, prefix.Length);
            Array.Copy(output.Chars, output.Offset, result.Chars, prefix.Length, output.Length);
            result.Length = prefix.Length + output.Length;
            return result;
        }
    }

    public override void Write(CharsRef prefix, DataOutput @out)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        @out.WriteVInt(prefix.Length);
        // TODO: maybe UTF8?
        for (int idx = 0; idx < prefix.Length; idx++)
        {
            @out.WriteVInt(prefix.Chars[prefix.Offset + idx]);
        }
    }

    public override CharsRef Read(DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len == 0)
        {
            return noOutput;
        }
        else
        {
            CharsRef output = new CharsRef(len);
            for (int idx = 0; idx < len; idx++)
            {
                output.Chars[idx] = (char)@in.ReadVInt();
            }

            output.Length = len;
            return output;
        }
    }

    public override void SkipOutput(DataInput @in)
    {
        int len = @in.ReadVInt();
        for (int idx = 0; idx < len; idx++)
        {
            @in.ReadVInt();
        }
    }

    public override CharsRef NoOutput => noOutput;

    public override string OutputToString(CharsRef output)
    {
        return output.ToString();
    }

    private static readonly long BaseNumBytes = RamUsageEstimator.ShallowSizeOf(noOutput);
    public override long GetRamBytesUsed(CharsRef output)
    {
        return BaseNumBytes + RamUsageEstimator.SizeOf(output.Chars);
    }
}
