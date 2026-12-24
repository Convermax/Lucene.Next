// javadocs
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using System.Text;

namespace Lucene.Misc.Util.Fst;

/// <summary>
/// <para>
/// Wraps another Outputs implementation and encodes one or more of its output values. You can use
/// this when a single input may need to map to more than one output, maintaining order: pass the
/// same input with a different output by calling <c>FSTCompiler.Add(IntsRef, object)</c> multiple
/// times. The builder will then combine the outputs using the <c>Outputs.Merge(object, object)</c>
/// method.
/// </para>
/// <para>
/// The resulting FST may not be minimal when an input has more than one output, as this requires
/// pushing all multi-output values to a final state.
/// </para>
/// <para>
/// NOTE: the only way to create multiple outputs is to add the same input to the FST multiple
/// times in a row. This is how the FST maps a single input to multiple outputs (e.g. you cannot pass
/// a List&lt;Object&gt; to <c>FSTCompiler.Add</c>). If your outputs are longs, and you need at most
/// 2, then use <see cref="UpToTwoPositiveIntOutputs"/> instead since it stores the outputs more compactly
/// (by stealing a bit from each long value).
/// </para>
/// <para>
/// NOTE: this cannot wrap itself (ie you cannot make an FST with List&lt;List&lt;Object&gt;&gt;
/// outputs using this).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class ListOfOutputs<T> : Outputs<object>
{
    private readonly Outputs<T> outputs;
    public ListOfOutputs(Outputs<T> outputs)
    {
        this.outputs = outputs;
    }

    private sealed class OutputList : List<T>
    {
        public OutputList()
        {
        }

        public OutputList(int capacity) : base(capacity)
        {
        }

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj))
                return true;
            if (obj is IList<T> other && Count == other.Count)
            {
                var comparer = EqualityComparer<T>.Default;
                for (int i = 0; i < Count; i++)
                {
                    if (!comparer.Equals(this[i], other[i]))
                        return false;
                }
                return true;
            }
            return false;
        }

        public override int GetHashCode()
        {
            int h = 1;
            foreach (T e in this)
            {
                h = 31 * h + (e is null ? 0 : e.GetHashCode());
            }
            return h;
        }
    }

    private static T Cast(object output)
    {
        if (typeof(T) == typeof(Long) && output is long l)
        {
            return (T)(object)(Long)l;
        }

        return (T)output;
    }

    public override object Common(object output1, object output2)
    {
        // These will never be a list:
        return outputs.Common(Cast(output1), Cast(output2));
    }

    public override object Subtract(object @object, object inc)
    {
        // These will never be a list:
        return outputs.Subtract(Cast(@object), Cast(inc));
    }

    public override object Add(object prefix, object output)
    {
        if (Asserts.Enabled && !(!(prefix is IList<T>)))
            throw new InvalidOperationException("!(prefixisIList)");
        if (!(output is IList<T>))
        {
            return outputs.Add(Cast(prefix), Cast(output));
        }
        else
        {
            IList<T> outputList = (IList<T>)output;
            IList<T> addedList = new OutputList(outputList.Count);
            foreach (T _output in outputList)
            {
                addedList.Add(outputs.Add(Cast(prefix), _output));
            }

            return addedList;
        }
    }

    public override void Write(object output, DataOutput @out)
    {
        if (Asserts.Enabled && !(!(output is IList<T>)))
            throw new InvalidOperationException("!(outputisIList)");
        outputs.Write(Cast(output), @out);
    }

    public override void WriteFinalOutput(object output, DataOutput @out)
    {
        if (!(output is IList<T>))
        {
            @out.WriteVInt(1);
            outputs.Write(Cast(output), @out);
        }
        else
        {
            IList<T> outputList = (IList<T>)output;
            @out.WriteVInt(outputList.Count);
            foreach (T eachOutput in outputList)
            {
                outputs.Write(eachOutput, @out);
            }
        }
    }

    public override object Read(DataInput @in)
    {
        return outputs.Read(@in);
    }

    public override void SkipOutput(DataInput @in)
    {
        outputs.SkipOutput(@in);
    }

    public override object ReadFinalOutput(DataInput @in)
    {
        int count = @in.ReadVInt();
        if (count == 1)
        {
            return outputs.Read(@in);
        }
        else
        {
            IList<T> outputList = new OutputList(count);
            for (int i = 0; i < count; i++)
            {
                outputList.Add(outputs.Read(@in));
            }

            return outputList;
        }
    }

    public override void SkipFinalOutput(DataInput @in)
    {
        int count = @in.ReadVInt();
        for (int i = 0; i < count; i++)
        {
            outputs.SkipOutput(@in);
        }
    }

    public override object GetNoOutput()
    {
        return outputs.GetNoOutput();
    }

    public override string OutputToString(object output)
    {
        if (!(output is IList<T>))
        {
            return outputs.OutputToString(Cast(output));
        }
        else
        {
            IList<T> outputList = (IList<T>)output;
            StringBuilder b = new StringBuilder();
            b.Append('[');
            for (int i = 0; i < outputList.Count; i++)
            {
                if (i > 0)
                {
                    b.Append(", ");
                }

                b.Append(outputs.OutputToString(outputList[i]));
            }

            b.Append(']');
            return b.ToString();
        }
    }

    public override object Merge(object first, object second)
    {
        IList<T> outputList = new OutputList();
        if (!(first is IList<T>))
        {
            outputList.Add(Cast(first));
        }
        else
        {
            outputList.AddAll((IList<T>)first);
        }

        if (!(second is IList<T>))
        {
            outputList.Add(Cast(second));
        }
        else
        {
            outputList.AddAll((IList<T>)second);
        }

        // System.out.println("MERGE: now " + outputList.size() + " first=" + outputToString(first) + "
        // second=" + outputToString(second));
        // System.out.println("  return " + outputToString(outputList));
        return outputList;
    }

    public override string ToString()
    {
        return "OneOrMoreOutputs(" + outputs + ")";
    }

    public IList<T> AsList(object output)
    {
        if (!(output is IList<T>))
        {
            IList<T> result = new OutputList(1);
            result.Add(Cast(output));
            return result;
        }
        else
        {
            return (IList<T>)output;
        }
    }

    private static readonly long BASE_LIST_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(new List<object>());
    public override long RamBytesUsed(object output)
    {
        long bytes = 0;
        if (output is IList<T>)
        {
            bytes += BASE_LIST_NUM_BYTES;
            IList<T> outputList = (IList<T>)output;
            foreach (T _output in outputList)
            {
                bytes += outputs.RamBytesUsed(_output);
            }

            // 2 * to allow for ArrayList's oversizing:
            bytes += 2L * outputList.Count * RamUsageEstimator.NUM_BYTES_OBJECT_REF;
        }
        else
        {
            bytes += outputs.RamBytesUsed(Cast(output));
        }

        return bytes;
    }
}
