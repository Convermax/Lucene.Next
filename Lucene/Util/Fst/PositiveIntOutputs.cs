using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// An FST <see cref="Outputs{T}"/> implementation where each output is a non-negative long value.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class PositiveIntOutputs : Outputs<Long>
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

    public override Long Common(Long output1, Long output2)
    {
        if (Asserts.Enabled && !Valid(output1))
            throw new InvalidOperationException("Valid(output1)");
        if (Asserts.Enabled && !Valid(output2))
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

    public override Long Subtract(Long output, Long inc)
    {
        if (Asserts.Enabled && !Valid(output))
            throw new InvalidOperationException("Valid(output)");
        if (Asserts.Enabled && !Valid(inc))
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

    public override Long Add(Long prefix, Long output)
    {
        if (Asserts.Enabled && !Valid(prefix))
            throw new InvalidOperationException("Valid(prefix)");
        if (Asserts.Enabled && !Valid(output))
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

    public override void Write(Long output, DataOutput @out)
    {
        if (Asserts.Enabled && !Valid(output))
            throw new InvalidOperationException("Valid(output)");
        @out.WriteVLong(output);
    }

    public override Long Read(DataInput @in)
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

    private bool Valid(Long o)
    {
        if (Asserts.Enabled && !(o != null))
            throw new InvalidOperationException("o!=null");
        if (Asserts.Enabled && !(o == NO_OUTPUT || o > 0))
            throw new InvalidOperationException("o=" + o);
        return true;
    }

    public override Long GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(Long output)
    {
        return output.ToString();
    }

    public override string ToString()
    {
        return "PositiveIntOutputs";
    }

    public override long RamBytesUsed(Long output)
    {
        return RamUsageEstimator.SizeOf(output);
    }
}
