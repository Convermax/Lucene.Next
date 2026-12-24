namespace Lucene.Index;

public class SegmentReadState
{
    /// <summary>
    /// {@link Directory} where this segment is read from.
    /// </summary>
    public readonly Lucene.Store.Directory directory;
    /// <summary>
    /// {@link SegmentInfo} describing this segment.
    /// </summary>
    public readonly Lucene.Index.SegmentInfo segmentInfo;
    /// <summary>
    /// {@link FieldInfos} describing all fields in this segment.
    /// </summary>
    public readonly FieldInfos fieldInfos;
    /// <summary>
    /// {@link IOContext} to pass to {@link Directory#openInput(String,IOContext)}.
    /// </summary>
    public readonly Lucene.Store.IOContext context;
    /// <summary>
    /// Unique suffix for any postings files read for this segment. {@link PerFieldPostingsFormat} sets
    /// this for each of the postings formats it wraps. If you create a new {@link PostingsFormat} then
    /// any files you write/read must be derived using this suffix (use {@link
    /// IndexFileNames#segmentFileName(String,String,String)}).
    /// </summary>
    public readonly string segmentSuffix;
    /// <summary>
    /// Create a {@code SegmentReadState}.
    /// </summary>
    public SegmentReadState(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo info, FieldInfos fieldInfos, Lucene.Store.IOContext context) : this(dir, info, fieldInfos, context, "")
    {
    }

    /// <summary>
    /// Create a {@code SegmentReadState}.
    /// </summary>
    public SegmentReadState(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo info, FieldInfos fieldInfos, Lucene.Store.IOContext context, string segmentSuffix)
    {
        this.directory = dir;
        this.segmentInfo = info;
        this.fieldInfos = fieldInfos;
        this.context = context;
        this.segmentSuffix = segmentSuffix;
    }

    /// <summary>
    /// Create a {@code SegmentReadState} with a new {@link IOContext}.
    /// </summary>
    public SegmentReadState(SegmentReadState other, Lucene.Store.IOContext context)
    {
        this.directory = other.directory;
        this.segmentInfo = other.segmentInfo;
        this.fieldInfos = other.fieldInfos;
        this.context = context;
        this.segmentSuffix = other.segmentSuffix;
    }

    /// <summary>
    /// Create a {@code SegmentReadState}.
    /// </summary>
    public SegmentReadState(SegmentReadState other, string newSegmentSuffix)
    {
        this.directory = other.directory;
        this.segmentInfo = other.segmentInfo;
        this.fieldInfos = other.fieldInfos;
        this.context = other.context;
        this.segmentSuffix = newSegmentSuffix;
    }

    /// <summary>
    /// Returns a copy of this state whose context carries the given hints in place of its own.
    /// </summary>
    public virtual SegmentReadState WithHints(params object[] hints)
    {
        return new SegmentReadState(this, context.WithHints(hints));
    }
}
