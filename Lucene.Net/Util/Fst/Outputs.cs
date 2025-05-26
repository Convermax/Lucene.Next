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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Fst;
public abstract class Outputs<T>
{
    // TODO: maybe change this API to allow for re-use of the
    // output instances -- this is an insane amount of garbage
    // (new object per byte/char/int) if eg used during
    // analysis
    /// <summary>
    /// Eg common("foobar", "food") -&gt; "foo"
    /// </summary>
    public abstract T Common(T output1, T output2);
    /// <summary>
    /// Eg subtract("foobar", "foo") -&gt; "bar"
    /// </summary>
    public abstract T Subtract(T output, T inc);
    /// <summary>
    /// Eg add("foo", "bar") -&gt; "foobar"
    /// </summary>
    public abstract T Add(T prefix, T output);
    /// <summary>
    /// Encode an output value into a {@link DataOutput}.
    /// </summary>
    public abstract void Write(T output, Org.Apache.Lucene.Store.DataOutput @out);
    /// <summary>
    /// Encode an final node output value into a {@link DataOutput}. By default this just calls {@link
    /// #write(Object, DataOutput)}.
    /// </summary>
    public virtual void WriteFinalOutput(T output, Org.Apache.Lucene.Store.DataOutput @out)
    {
        Write(output, @out);
    }

    /// <summary>
    /// Decode an output value previously written with {@link #write(Object, DataOutput)}.
    /// </summary>
    public abstract T Read(Org.Apache.Lucene.Store.DataInput @in);
    /// <summary>
    /// Skip the output; defaults to just calling {@link #read} and discarding the result.
    /// </summary>
    public virtual void SkipOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        Read(@in);
    }

    /// <summary>
    /// Decode an output value previously written with {@link #writeFinalOutput(Object, DataOutput)}.
    /// By default this just calls {@link #read(DataInput)}.
    /// </summary>
    public virtual T ReadFinalOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        return Read(@in);
    }

    /// <summary>
    /// Skip the output previously written with {@link #writeFinalOutput}; defaults to just calling
    /// {@link #readFinalOutput} and discarding the result.
    /// </summary>
    public virtual void SkipFinalOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        SkipOutput(@in);
    }

    /// <summary>
    /// NOTE: this output is compared with == so you must ensure that all methods return the single
    /// object if it's really no output
    /// </summary>
    public abstract T GetNoOutput();
    public abstract string OutputToString(T output);
    public virtual T Merge(T first, T second)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Return memory usage for the provided output.
    /// </summary>
    /// <remarks>@seeAccountable</remarks>
    public abstract long RamBytesUsed(T output);
}