using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// An FST <see cref="Outputs{T}"/> implementation where each output is a sequence of bytes.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class ByteSequenceOutputs : Outputs<BytesRef>
{
    private static readonly BytesRef noOutput = new BytesRef();
    private static readonly ByteSequenceOutputs singleton = new ByteSequenceOutputs();
    private ByteSequenceOutputs()
    {
    }

    public static ByteSequenceOutputs Singleton => singleton;

    public override BytesRef Common(BytesRef output1, BytesRef output2)
    {
        if (Asserts.Enabled && !(output1 != null))
            throw new InvalidOperationException("output1!=null");
        if (Asserts.Enabled && !(output2 != null))
            throw new InvalidOperationException("output2!=null");
        int mismatchPos = Arrays.Mismatch(output1.Bytes, output1.Offset, output1.Offset + output1.Length, output2.Bytes, output2.Offset, output2.Offset + output2.Length);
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
            return new BytesRef(output1.Bytes, output1.Offset, mismatchPos);
        }
    }

    public override BytesRef Subtract(BytesRef output, BytesRef inc)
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
        else
        {
            if (Asserts.Enabled && !StringHelper.StartsWith(output, inc))
                throw new InvalidOperationException("StringHelper.StartsWith(output,inc)");
            if (inc.Length == output.Length)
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
                return new BytesRef(output.Bytes, output.Offset + inc.Length, output.Length - inc.Length);
            }
        }
    }

    public override BytesRef Add(BytesRef prefix, BytesRef output)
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
            BytesRef result = new BytesRef(prefix.Length + output.Length);
            Array.Copy(prefix.Bytes, prefix.Offset, result.Bytes, 0, prefix.Length);
            Array.Copy(output.Bytes, output.Offset, result.Bytes, prefix.Length, output.Length);
            result.Length = prefix.Length + output.Length;
            return result;
        }
    }

    public override void Write(BytesRef prefix, DataOutput @out)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        @out.WriteVInt(prefix.Length);
        @out.WriteBytes(prefix.Bytes, prefix.Offset, prefix.Length);
    }

    public override BytesRef Read(DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len == 0)
        {
            return noOutput;
        }
        else
        {
            BytesRef output = new BytesRef(len);
            @in.ReadBytes(output.Bytes, 0, len);
            output.Length = len;
            return output;
        }
    }

    public override void SkipOutput(DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len != 0)
        {
            @in.SkipBytes(len);
        }
    }

    public override BytesRef NoOutput => noOutput;

    public override string OutputToString(BytesRef output)
    {
        return output.ToString();
    }

    private static readonly long BaseNumBytes = RamUsageEstimator.ShallowSizeOf(noOutput);
    public override long GetRamBytesUsed(BytesRef output)
    {
        return BaseNumBytes + RamUsageEstimator.SizeOf(output.Bytes);
    }

    public override string ToString()
    {
        return "ByteSequenceOutputs";
    }
}
