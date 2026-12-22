using Lucene.Store;
// javadocs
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
public sealed class ListOfOutputs<T> : Outputs<object>
{
    private readonly Outputs<T> outputs;
    public ListOfOutputs(Outputs<T> outputs)
    {
        this.outputs = outputs;
    }

    public override object Common(object output1, object output2)
    {
        // These will never be a list:
        return outputs.Common((T)(output1), (T)(output2));
    }

    public override object Subtract(object @object, object inc)
    {
        // These will never be a list:
        return outputs.Subtract((T)(@object), (T)(inc));
    }

    public override object Add(object prefix, object output)
    {
        if (!(!(prefix is IList<T>)))
            throw new InvalidOperationException("!(prefixisIList)");
        if (!(output is IList<T>))
        {
            return outputs.Add((T)(prefix), (T)(output));
        }
        else
        {
            IList<T> outputList = (IList<T>)(output);
            IList<T> addedList = new List<T>(outputList.Count);
            foreach (T _output in outputList)
            {
                addedList.Add(outputs.Add((T)(prefix), _output));
            }

            return addedList;
        }
    }

    public override void Write(object output, Lucene.Store.DataOutput @out)
    {
        if (!(!(output is IList<T>)))
            throw new InvalidOperationException("!(outputisIList)");
        outputs.Write((T)(output), @out);
    }

    public override void WriteFinalOutput(object output, Lucene.Store.DataOutput @out)
    {
        if (!(output is IList<T>))
        {
            @out.WriteVInt(1);
            outputs.Write((T)(output), @out);
        }
        else
        {
            IList<T> outputList = (IList<T>)(output);
            @out.WriteVInt(outputList.Count);
            foreach (T eachOutput in outputList)
            {
                outputs.Write(eachOutput, @out);
            }
        }
    }

    public override object Read(Lucene.Store.DataInput @in)
    {
        return outputs.Read(@in);
    }

    public override void SkipOutput(Lucene.Store.DataInput @in)
    {
        outputs.SkipOutput(@in);
    }

    public override object ReadFinalOutput(Lucene.Store.DataInput @in)
    {
        int count = @in.ReadVInt();
        if (count == 1)
        {
            return outputs.Read(@in);
        }
        else
        {
            IList<T> outputList = new List<T>(count);
            for (int i = 0; i < count; i++)
            {
                outputList.Add(outputs.Read(@in));
            }

            return outputList;
        }
    }

    public override void SkipFinalOutput(Lucene.Store.DataInput @in)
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
            return outputs.OutputToString((T)(output));
        }
        else
        {
            IList<T> outputList = (IList<T>)(output);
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
        IList<T> outputList = new List<T>();
        if (!(first is IList<T>))
        {
            outputList.Add((T)(first));
        }
        else
        {
            outputList.AddAll((IList<T>)(first));
        }

        if (!(second is IList<T>))
        {
            outputList.Add((T)(second));
        }
        else
        {
            outputList.AddAll((IList<T>)(second));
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
            IList<T> result = new List<T>(1);
            result.Add((T)(output));
            return result;
        }
        else
        {
            return (IList<T>)(output);
        }
    }

    private static readonly long BASE_LIST_NUM_BYTES = RamUsageEstimator.ShallowSizeOf(new List<object>());
    public override long RamBytesUsed(object output)
    {
        long bytes = 0;
        if (output is IList<T>)
        {
            bytes += BASE_LIST_NUM_BYTES;
            IList<T> outputList = (IList<T>)(output);
            foreach (T _output in outputList)
            {
                bytes += outputs.RamBytesUsed(_output);
            }

            // 2 * to allow for ArrayList's oversizing:
            bytes += 2L * outputList.Count * RamUsageEstimator.NUM_BYTES_OBJECT_REF;
        }
        else
        {
            bytes += outputs.RamBytesUsed((T)(output));
        }

        return bytes;
    }
}