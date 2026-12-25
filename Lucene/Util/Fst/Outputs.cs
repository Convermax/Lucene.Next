using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// <para>
/// Represents the outputs for an FST, providing the basic algebra required for building and
/// traversing the FST.
/// </para>
/// <para>
/// Note that any operation that returns noOutput must return the same singleton object from
/// <c>GetNoOutput</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    /// Encode an output value into a <see cref="DataOutput"/>.
    /// </summary>
    public abstract void Write(T output, DataOutput @out);
    /// <summary>
    /// Encode an final node output value into a <see cref="DataOutput"/>. By default this just calls <see cref="Write(T, DataOutput)"/>.
    /// </summary>
    public virtual void WriteFinalOutput(T output, DataOutput @out)
    {
        Write(output, @out);
    }

    /// <summary>
    /// Decode an output value previously written with <see cref="Write(T, DataOutput)"/>.
    /// </summary>
    public abstract T Read(DataInput @in);
    /// <summary>
    /// Skip the output; defaults to just calling <see cref="Read"/> and discarding the result.
    /// </summary>
    public virtual void SkipOutput(DataInput @in)
    {
        Read(@in);
    }

    /// <summary>
    /// Decode an output value previously written with <see cref="WriteFinalOutput(T, DataOutput)"/>.
    /// By default this just calls <see cref="Read(DataInput)"/>.
    /// </summary>
    public virtual T ReadFinalOutput(DataInput @in)
    {
        return Read(@in);
    }

    /// <summary>
    /// Skip the output previously written with <see cref="WriteFinalOutput"/>; defaults to just calling
    /// <see cref="ReadFinalOutput"/> and discarding the result.
    /// </summary>
    public virtual void SkipFinalOutput(DataInput @in)
    {
        SkipOutput(@in);
    }

    /// <summary>
    /// NOTE: this output is compared with == so you must ensure that all methods return the single
    /// object if it's really no output
    /// </summary>
    public abstract T NoOutput { get; }
    public abstract string OutputToString(T output);
    public virtual T Merge(T first, T second)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Return memory usage for the provided output.
    /// </summary>
    /// <seealso cref="Lucene.Util.IAccountable"/>
    public abstract long GetRamBytesUsed(T output);
}
