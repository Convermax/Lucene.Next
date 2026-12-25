using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Holder class for common parameters used during write.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SegmentWriteState
{
    /// <summary>
    /// <see cref="InfoStream"/> used for debugging messages.
    /// </summary>
    public readonly InfoStream InfoStream;
    /// <summary>
    /// <see cref="Directory"/> where this segment will be written to.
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
    /// Number of deleted documents set while flushing the segment.
    /// </summary>
    public int DelCountOnFlush;
    /// <summary>
    /// Number of only soft deleted documents set while flushing the segment.
    /// </summary>
    public int SoftDelCountOnFlush;
    /// <summary>
    /// Deletes and updates to apply while we are flushing the segment. A Term is enrolled in here if
    /// it was deleted/updated at one point, and it's mapped to the docIDUpto, meaning any docID &lt;
    /// docIDUpto containing this term should be deleted/updated.
    /// </summary>
    internal readonly BufferedUpdates segUpdates;
    /// <summary>
    /// <see cref="FixedBitSet"/> recording live documents; this is only set if there is one or more deleted
    /// documents.
    /// </summary>
    public FixedBitSet LiveDocs;
    /// <summary>
    /// <para>
    /// Unique suffix for any postings files written for this segment. <see cref="Lucene.Codecs.PerField.PerFieldPostingsFormat"/>
    /// sets this for each of the postings formats it wraps. If you create a new <see cref="Lucene.Codecs.PostingsFormat"/>
    /// then any files you write/read must be derived using this suffix (use <see cref="IndexFileNames.SegmentFileName(string, string, string)"/>).
    /// </para>
    /// <para>
    /// Note: the suffix must be either empty, or be a textual suffix contain exactly two parts
    /// (separated by underscore), or be a base36 generation.
    /// </para>
    /// </summary>
    public readonly string SegmentSuffix;
    /// <summary>
    /// <see cref="IOContext"/> for all writes; you should pass this to <c>Directory.CreateOutput(string, IOContext)</c>.
    /// </summary>
    public readonly IOContext Context;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal SegmentWriteState(InfoStream infoStream, Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, BufferedUpdates segUpdates, IOContext context) : this(infoStream, directory, segmentInfo, fieldInfos, segUpdates, context, "")
    {
    }

    /// <summary>
    /// Constructor which takes segment suffix.
    /// </summary>
    /// <seealso cref="SegmentWriteState(InfoStream, Directory, SegmentInfo, FieldInfos, BufferedUpdates, IOContext)"/>
    internal SegmentWriteState(InfoStream infoStream, Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, BufferedUpdates segUpdates, IOContext context, string segmentSuffix)
    {
        this.InfoStream = infoStream;
        this.segUpdates = segUpdates;
        this.Directory = directory;
        this.SegmentInfo = segmentInfo;
        this.FieldInfos = fieldInfos;
        if (Asserts.Enabled && !AssertSegmentSuffix(segmentSuffix))
            throw new InvalidOperationException("AssertSegmentSuffix(segmentSuffix)");
        this.SegmentSuffix = segmentSuffix;
        this.Context = context;
    }

    /// <summary>
    /// Create a shallow copy of <see cref="Lucene.Index.SegmentWriteState"/> with a new <see cref="IOContext"/>.
    /// </summary>
    public SegmentWriteState(SegmentWriteState state, IOContext context)
    {
        InfoStream = state.InfoStream;
        Directory = state.Directory;
        SegmentInfo = state.SegmentInfo;
        FieldInfos = state.FieldInfos;
        this.Context = context;
        SegmentSuffix = state.SegmentSuffix;
        segUpdates = state.segUpdates;
        DelCountOnFlush = state.DelCountOnFlush;
        LiveDocs = state.LiveDocs;
    }

    /// <summary>
    /// Create a shallow copy of <see cref="Lucene.Index.SegmentWriteState"/> with a new segment suffix.
    /// </summary>
    public SegmentWriteState(SegmentWriteState state, string segmentSuffix)
    {
        InfoStream = state.InfoStream;
        Directory = state.Directory;
        SegmentInfo = state.SegmentInfo;
        FieldInfos = state.FieldInfos;
        Context = state.Context;
        this.SegmentSuffix = segmentSuffix;
        segUpdates = state.segUpdates;
        DelCountOnFlush = state.DelCountOnFlush;
        LiveDocs = state.LiveDocs;
    }

    // currently only used by assert? clean up and make real check?
    // either it's a segment suffix (_X_Y) or it's a parsable generation
    // TODO: this is very confusing how ReadersAndUpdates passes generations via
    // this mechanism, maybe add 'generation' explicitly to ctor create the 'actual suffix' here?
    private bool AssertSegmentSuffix(string segmentSuffix)
    {
        if (Asserts.Enabled && !(segmentSuffix != null))
            throw new InvalidOperationException("segmentSuffix!=null");
        if (!segmentSuffix.IsEmpty())
        {
            int numParts = segmentSuffix.Split("_").Length;
            if (numParts == 2)
            {
                return true;
            }
            else if (numParts == 1)
            {
                LongUtils.ToInt64(segmentSuffix, Character.MaxRadix);
                return true;
            }

            // invalid
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns a copy of this state whose context carries the given hints in place of its own.
    /// </summary>
    public virtual SegmentWriteState WithHints(params object[] hints)
    {
        return new SegmentWriteState(this, Context.WithHints(hints));
    }
}
