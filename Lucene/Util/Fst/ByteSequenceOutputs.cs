using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// An FST <see cref="Outputs{T}"/> implementation where each output is a sequence of bytes.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class ByteSequenceOutputs : Outputs<BytesRef>
{
    private static readonly BytesRef NO_OUTPUT = new BytesRef();
    private static readonly ByteSequenceOutputs singleton = new ByteSequenceOutputs();
    private ByteSequenceOutputs()
    {
    }

    public static ByteSequenceOutputs GetSingleton()
    {
        return singleton;
    }

    public override BytesRef Common(BytesRef output1, BytesRef output2)
    {
        if (Asserts.Enabled && !(output1 != null))
            throw new InvalidOperationException("output1!=null");
        if (Asserts.Enabled && !(output2 != null))
            throw new InvalidOperationException("output2!=null");
        int mismatchPos = Arrays.Mismatch(output1.bytes, output1.offset, output1.offset + output1.length, output2.bytes, output2.offset, output2.offset + output2.length);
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
            return new BytesRef(output1.bytes, output1.offset, mismatchPos);
        }
    }

    public override BytesRef Subtract(BytesRef output, BytesRef inc)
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
        else
        {
            if (Asserts.Enabled && !StringHelper.StartsWith(output, inc))
                throw new InvalidOperationException("StringHelper.StartsWith(output,inc)");
            if (inc.length == output.length)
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
                return new BytesRef(output.bytes, output.offset + inc.length, output.length - inc.length);
            }
        }
    }

    public override BytesRef Add(BytesRef prefix, BytesRef output)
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
            BytesRef result = new BytesRef(prefix.length + output.length);
            Array.Copy(prefix.bytes, prefix.offset, result.bytes, 0, prefix.length);
            Array.Copy(output.bytes, output.offset, result.bytes, prefix.length, output.length);
            result.length = prefix.length + output.length;
            return result;
        }
    }

    public override void Write(BytesRef prefix, DataOutput @out)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        @out.WriteVInt(prefix.length);
        @out.WriteBytes(prefix.bytes, prefix.offset, prefix.length);
    }

    public override BytesRef Read(DataInput @in)
    {
        int len = @in.ReadVInt();
        if (len == 0)
        {
            return NO_OUTPUT;
        }
        else
        {
            BytesRef output = new BytesRef(len);
            @in.ReadBytes(output.bytes, 0, len);
            output.length = len;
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

    public override BytesRef GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(BytesRef output)
    {
        return output.ToString();
    }

    private static readonly long BASE_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(NO_OUTPUT);
    public override long RamBytesUsed(BytesRef output)
    {
        return BASE_NUM_BYTES + RamUsageEstimator.SizeOf(output.bytes);
    }

    public override string ToString()
    {
        return "ByteSequenceOutputs";
    }
}
