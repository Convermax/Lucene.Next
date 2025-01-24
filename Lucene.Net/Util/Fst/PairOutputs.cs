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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Fst;
public class PairOutputs<A, B> : Outputs<PairOutputs.Pair<A, B>>
{
    private readonly Pair<A, B> NO_OUTPUT;
    private readonly Outputs<A> outputs1;
    private readonly Outputs<B> outputs2;
    /// <summary>
    /// Holds a single pair of two outputs.
    /// </summary>
    public class Pair<A, B>
    {
        public readonly A output1;
        public readonly B output2;
        // use newPair
        private Pair(A output1, B output2)
        {
            this.output1 = output1;
            this.output2 = output2;
        }

        public override bool Equals(object other)
        {
            if (other == this)
            {
                return true;
            }
            else if (other is Pair)
            {
                Pair pair = (Pair)(other);
                return output1.Equals(pair.output1) && output2.Equals(pair.output2);
            }
            else
            {
                return false;
            }
        }

        public override int GetHashCode()
        {
            return output1.GetHashCode() + output2.GetHashCode();
        }

        public override string ToString()
        {
            return "Pair(" + output1 + "," + output2 + ")";
        }
    }

    public PairOutputs(Outputs<A> outputs1, Outputs<B> outputs2)
    {
        this.outputs1 = outputs1;
        this.outputs2 = outputs2;
        NO_OUTPUT = new Pair(outputs1.GetNoOutput(), outputs2.GetNoOutput());
    }

    /// <summary>
    /// Create a new Pair
    /// </summary>
    public virtual Pair<A, B> NewPair(A a, B b)
    {
        if (a.Equals(outputs1.GetNoOutput()))
        {
            a = outputs1.GetNoOutput();
        }

        if (b.Equals(outputs2.GetNoOutput()))
        {
            b = outputs2.GetNoOutput();
        }

        if (a == outputs1.GetNoOutput() && b == outputs2.GetNoOutput())
        {
            return NO_OUTPUT;
        }
        else
        {
            Pair<A, B> p = new Pair(a, b);
            if (!(Valid(p)))
                throw new InvalidOperationException();
            return p;
        }
    }

    // for assert
    private bool Valid(Pair<A, B> pair)
    {
        bool noOutput1 = pair.output1.Equals(outputs1.GetNoOutput());
        bool noOutput2 = pair.output2.Equals(outputs2.GetNoOutput());
        if (noOutput1 && pair.output1 != outputs1.GetNoOutput())
        {
            return false;
        }

        if (noOutput2 && pair.output2 != outputs2.GetNoOutput())
        {
            return false;
        }

        if (noOutput1 && noOutput2)
        {
            if (pair != NO_OUTPUT)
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

    public virtual Pair<A, B> Common(Pair<A, B> pair1, Pair<A, B> pair2)
    {
        if (!(Valid(pair1)))
            throw new InvalidOperationException();
        if (!(Valid(pair2)))
            throw new InvalidOperationException();
        return NewPair(outputs1.Common(pair1.output1, pair2.output1), outputs2.Common(pair1.output2, pair2.output2));
    }

    public virtual Pair<A, B> Subtract(Pair<A, B> output, Pair<A, B> inc)
    {
        if (!(Valid(output)))
            throw new InvalidOperationException();
        if (!(Valid(inc)))
            throw new InvalidOperationException();
        return NewPair(outputs1.Subtract(output.output1, inc.output1), outputs2.Subtract(output.output2, inc.output2));
    }

    public virtual Pair<A, B> Add(Pair<A, B> prefix, Pair<A, B> output)
    {
        if (!(Valid(prefix)))
            throw new InvalidOperationException();
        if (!(Valid(output)))
            throw new InvalidOperationException();
        return NewPair(outputs1.Add(prefix.output1, output.output1), outputs2.Add(prefix.output2, output.output2));
    }

    public virtual void Write(Pair<A, B> output, Org.Apache.Lucene.Store.DataOutput writer)
    {
        if (!(Valid(output)))
            throw new InvalidOperationException();
        outputs1.Write(output.output1, writer);
        outputs2.Write(output.output2, writer);
    }

    public override Pair<A, B> Read(Org.Apache.Lucene.Store.DataInput @in)
    {
        A output1 = outputs1.Read(@in);
        B output2 = outputs2.Read(@in);
        return NewPair(output1, output2);
    }

    public override void SkipOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        outputs1.SkipOutput(@in);
        outputs2.SkipOutput(@in);
    }

    public override Pair<A, B> GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public virtual string OutputToString(Pair<A, B> output)
    {
        if (!(Valid(output)))
            throw new InvalidOperationException();
        return "<pair:" + outputs1.OutputToString(output.output1) + "," + outputs2.OutputToString(output.output2) + ">";
    }

    public override string ToString()
    {
        return "PairOutputs<" + outputs1 + "," + outputs2 + ">";
    }

    private static readonly long BASE_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(new Pair<object, object>(null, null));
    public virtual long RamBytesUsed(Pair<A, B> output)
    {
        long ramBytesUsed = BASE_NUM_BYTES;
        if (output.output1 != null)
        {
            ramBytesUsed += outputs1.RamBytesUsed(output.output1);
        }

        if (output.output2 != null)
        {
            ramBytesUsed += outputs2.RamBytesUsed(output.output2);
        }

        return ramBytesUsed;
    }

    public override Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> Common(Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output1, Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output2)
    {
        throw new NotImplementedException();
    }

    public override Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> Subtract(Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output, Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> inc)
    {
        throw new NotImplementedException();
    }

    public override string OutputToString(Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output)
    {
        throw new NotImplementedException();
    }

    public override void Write(Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output, Org.Apache.Lucene.Store.DataOutput @out)
    {
        throw new NotImplementedException();
    }

    public override long RamBytesUsed(Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output)
    {
        throw new NotImplementedException();
    }

    public override Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> Add(Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> prefix, Org.Apache.Lucene.Util.Fst.PairOutputs.Pair<A, B> output)
    {
        throw new NotImplementedException();
    }
}