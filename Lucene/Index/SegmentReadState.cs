using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// Holder class for common parameters used during read.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SegmentReadState
{
    /// <summary>
    /// <see cref="Directory"/> where this segment is read from.
    /// </summary>
    public readonly Directory Directory;
    /// <summary>
    /// <see cref="SegmentInfo"/> describing this segment.
    /// </summary>
    public readonly SegmentInfo SegmentInfo;
    /// <summary>
    /// <see cref="FieldInfos"/> describing all fields in this segment.
    /// </summary>
    public readonly FieldInfos FieldInfos;
    /// <summary>
    /// <see cref="IOContext"/> to pass to <c>Directory.OpenInput(string, IOContext)</c>.
    /// </summary>
    public readonly IOContext Context;
    /// <summary>
    /// Unique suffix for any postings files read for this segment. <see cref="Lucene.Codecs.PerField.PerFieldPostingsFormat"/> sets
    /// this for each of the postings formats it wraps. If you create a new <see cref="Lucene.Codecs.PostingsFormat"/> then
    /// any files you write/read must be derived using this suffix (use <see cref="IndexFileNames.SegmentFileName(string, string, string)"/>).
    /// </summary>
    public readonly string SegmentSuffix;
    /// <summary>
    /// Create a <c>SegmentReadState</c>.
    /// </summary>
    public SegmentReadState(Directory dir, SegmentInfo info, FieldInfos fieldInfos, IOContext context) : this(dir, info, fieldInfos, context, "")
    {
    }

    /// <summary>
    /// Create a <c>SegmentReadState</c>.
    /// </summary>
    public SegmentReadState(Directory dir, SegmentInfo info, FieldInfos fieldInfos, IOContext context, string segmentSuffix)
    {
        this.Directory = dir;
        this.SegmentInfo = info;
        this.FieldInfos = fieldInfos;
        this.Context = context;
        this.SegmentSuffix = segmentSuffix;
    }

    /// <summary>
    /// Create a <c>SegmentReadState</c> with a new <see cref="IOContext"/>.
    /// </summary>
    public SegmentReadState(SegmentReadState other, IOContext context)
    {
        this.Directory = other.Directory;
        this.SegmentInfo = other.SegmentInfo;
        this.FieldInfos = other.FieldInfos;
        this.Context = context;
        this.SegmentSuffix = other.SegmentSuffix;
    }

    /// <summary>
    /// Create a <c>SegmentReadState</c>.
    /// </summary>
    public SegmentReadState(SegmentReadState other, string newSegmentSuffix)
    {
        this.Directory = other.Directory;
        this.SegmentInfo = other.SegmentInfo;
        this.FieldInfos = other.FieldInfos;
        this.Context = other.Context;
        this.SegmentSuffix = newSegmentSuffix;
    }

    /// <summary>
    /// Returns a copy of this state whose context carries the given hints in place of its own.
    /// </summary>
    public virtual SegmentReadState WithHints(params object[] hints)
    {
        return new SegmentReadState(this, Context.WithHints(hints));
    }
}
