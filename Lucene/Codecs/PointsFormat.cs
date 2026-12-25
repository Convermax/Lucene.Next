using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Encodes/decodes indexed points.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class PointsFormat
{
    /// <summary>
    /// Creates a new point format.
    /// </summary>
    protected PointsFormat()
    {
    }

    /// <summary>
    /// Writes a new segment
    /// </summary>
    public abstract PointsWriter GetFieldsWriter(SegmentWriteState state);
    /// <summary>
    /// Reads a segment. NOTE: by the time this call returns, it must hold open any files it will need
    /// to use; else, those files may be deleted. Additionally, required files may be deleted during
    /// the execution of this call before there is a chance to open them. Under these circumstances an
    /// IOException should be thrown by the implementation. IOExceptions are expected and will
    /// automatically cause a retry of the segment opening logic with the newly revised segments.
    /// </summary>
    public abstract PointsReader GetFieldsReader(SegmentReadState state);
    /// <summary>
    /// A <c>PointsFormat</c> that has nothing indexed
    /// </summary>
    public static readonly PointsFormat Empty = new AnonymousPointsFormat();
    private sealed class AnonymousPointsReader : PointsReader
    {
        public override void Dispose()
        {
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override PointValues GetValues(string field)
        {
            throw new ArgumentException("field=\"" + field + "\" was not indexed with points");
        }
    }

    private sealed class AnonymousPointsFormat : PointsFormat
    {
        public override PointsWriter GetFieldsWriter(SegmentWriteState state)
        {
            throw new NotSupportedException();
        }

        public override PointsReader GetFieldsReader(SegmentReadState state)
        {
            return new AnonymousPointsReader();
        }
    }
}
