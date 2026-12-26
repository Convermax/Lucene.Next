using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// An FST <see cref="Outputs{T}"/> implementation, holding two other outputs.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class PairOutputs<A, B> : Outputs<PairOutputs<A, B>.Pair<A, B>>
    where A : class
    where B : class
{
    private readonly Pair<A, B> noOutput;
    private readonly Outputs<A> outputs1;
    private readonly Outputs<B> outputs2;
    /// <summary>
    /// Holds a single pair of two outputs.
    /// </summary>
    public class Pair<A, B>
    {
        public readonly A Output1;
        public readonly B Output2;
        // use newPair
        internal Pair(A output1, B output2)
        {
            this.Output1 = output1;
            this.Output2 = output2;
        }

        public override bool Equals(object other)
        {
            if (other == this)
            {
                return true;
            }
            else if (other is Pair<A, B> pair)
            {
                return Output1.Equals(pair.Output1) && Output2.Equals(pair.Output2);
            }
            else
            {
                return false;
            }
        }

        public override int GetHashCode()
        {
            return Output1.GetHashCode() + Output2.GetHashCode();
        }

        public override string ToString()
        {
            return "Pair(" + Output1 + "," + Output2 + ")";
        }
    }

    public PairOutputs(Outputs<A> outputs1, Outputs<B> outputs2)
    {
        this.outputs1 = outputs1;
        this.outputs2 = outputs2;
        noOutput = new Pair<A, B>(outputs1.NoOutput, outputs2.NoOutput);
    }

    /// <summary>
    /// Create a new Pair
    /// </summary>
    public virtual Pair<A, B> NewPair(A a, B b)
    {
        if (a.Equals(outputs1.NoOutput))
        {
            a = outputs1.NoOutput;
        }

        if (b.Equals(outputs2.NoOutput))
        {
            b = outputs2.NoOutput;
        }

        if (a == outputs1.NoOutput && b == outputs2.NoOutput)
        {
            return noOutput;
        }
        else
        {
            Pair<A, B> p = new Pair<A, B>(a, b);
            if (Asserts.Enabled && !Valid(p))
                throw new InvalidOperationException("Valid(p)");
            return p;
        }
    }

    // for assert
    private bool Valid(Pair<A, B> pair)
    {
        bool noOutput1 = pair.Output1.Equals(outputs1.NoOutput);
        bool noOutput2 = pair.Output2.Equals(outputs2.NoOutput);
        if (noOutput1 && pair.Output1 != outputs1.NoOutput)
        {
            return false;
        }

        if (noOutput2 && pair.Output2 != outputs2.NoOutput)
        {
            return false;
        }

        if (noOutput1 && noOutput2)
        {
            if (pair != noOutput)
            {
                return false;
            }
            else
            {
                return true;
            }
        }
        else
        {
            return true;
        }
    }

    public override Pair<A, B> Common(Pair<A, B> pair1, Pair<A, B> pair2)
    {
        if (Asserts.Enabled && !Valid(pair1))
            throw new InvalidOperationException("Valid(pair1)");
        if (Asserts.Enabled && !Valid(pair2))
            throw new InvalidOperationException("Valid(pair2)");
        return NewPair(outputs1.Common(pair1.Output1, pair2.Output1), outputs2.Common(pair1.Output2, pair2.Output2));
    }

    public override Pair<A, B> Subtract(Pair<A, B> output, Pair<A, B> inc)
    {
        if (Asserts.Enabled && !Valid(output))
            throw new InvalidOperationException("Valid(output)");
        if (Asserts.Enabled && !Valid(inc))
            throw new InvalidOperationException("Valid(inc)");
        return NewPair(outputs1.Subtract(output.Output1, inc.Output1), outputs2.Subtract(output.Output2, inc.Output2));
    }

    public override Pair<A, B> Add(Pair<A, B> prefix, Pair<A, B> output)
    {
        if (Asserts.Enabled && !Valid(prefix))
            throw new InvalidOperationException("Valid(prefix)");
        if (Asserts.Enabled && !Valid(output))
            throw new InvalidOperationException("Valid(output)");
        // most arcs have nothing to add, and a pair never changes
        if (output == noOutput)
        {
            return prefix;
        }

        if (prefix == noOutput)
        {
            return output;
        }

        return NewPair(outputs1.Add(prefix.Output1, output.Output1), outputs2.Add(prefix.Output2, output.Output2));
    }

    public override void Write(Pair<A, B> output, DataOutput writer)
    {
        if (Asserts.Enabled && !Valid(output))
            throw new InvalidOperationException("Valid(output)");
        outputs1.Write(output.Output1, writer);
        outputs2.Write(output.Output2, writer);
    }

    public override Pair<A, B> Read(DataInput @in)
    {
        A output1 = outputs1.Read(@in);
        B output2 = outputs2.Read(@in);
        return NewPair(output1, output2);
    }

    public override void SkipOutput(DataInput @in)
    {
        outputs1.SkipOutput(@in);
        outputs2.SkipOutput(@in);
    }

    public override Pair<A, B> NoOutput => noOutput;

    public override string OutputToString(Pair<A, B> output)
    {
        if (Asserts.Enabled && !Valid(output))
            throw new InvalidOperationException("Valid(output)");
        return "<pair:" + outputs1.OutputToString(output.Output1) + "," + outputs2.OutputToString(output.Output2) + ">";
    }

    public override string ToString()
    {
        return "PairOutputs<" + outputs1 + "," + outputs2 + ">";
    }

    private static readonly long BaseNumBytes = RamUsageEstimator.ShallowSizeOf(new Pair<A, B>(null, null));
    public override long GetRamBytesUsed(Pair<A, B> output)
    {
        long ramBytesUsed = BaseNumBytes;
        if (output.Output1 != null)
        {
            ramBytesUsed += outputs1.GetRamBytesUsed(output.Output1);
        }

        if (output.Output2 != null)
        {
            ramBytesUsed += outputs2.GetRamBytesUsed(output.Output2);
        }

        return ramBytesUsed;
    }
}
