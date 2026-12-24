using Lucene.Store;

namespace Lucene.Misc.Store;

/// <summary>
/// <see cref="FilterDirectory"/> that tracks write amplification factor
/// </summary>
public sealed class ByteWritesTrackingDirectoryWrapper : FilterDirectory
{
    private readonly AtomicInt64 flushedBytes = new AtomicInt64();
    private readonly AtomicInt64 mergedBytes = new AtomicInt64();
    public readonly bool trackTempOutput;
    public ByteWritesTrackingDirectoryWrapper(Directory @in) : this(@in, false)
    {
    }

    /// <summary>
    /// Constructor with option to track tempOutput
    /// </summary>
    /// <param name = "in">input Directory</param>
    /// <param name = "trackTempOutput">if true, will also track temporary outputs created by this directory</param>
    public ByteWritesTrackingDirectoryWrapper(Directory @in, bool trackTempOutput) : base(@in)
    {
        this.trackTempOutput = trackTempOutput;
    }

    public override IndexOutput CreateOutput(string name, IOContext ioContext)
    {
        IndexOutput output = @in.CreateOutput(name, ioContext);
        return CreateByteTrackingOutput(output, ioContext.DoContext());
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext ioContext)
    {
        IndexOutput output = @in.CreateTempOutput(prefix, suffix, ioContext);
        return trackTempOutput ? CreateByteTrackingOutput(output, ioContext.DoContext()) : output;
    }

    private IndexOutput CreateByteTrackingOutput(IndexOutput output, IOContext.Context context)
    {
        switch (context)
        {
            case IOContext.Context.FLUSH:
                return new ByteTrackingIndexOutput(output, flushedBytes);
            case IOContext.Context.MERGE:
                return new ByteTrackingIndexOutput(output, mergedBytes);
            case IOContext.Context.DEFAULT:
            default:
                return output;
        }
    }

    public long GetFlushedBytes()
    {
        return flushedBytes.Get();
    }

    public long GetMergedBytes()
    {
        return mergedBytes.Get();
    }
}
