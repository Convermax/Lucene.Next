using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Controls the format of term vectors
/// </summary>
public abstract class TermVectorsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectorsFormat()
    {
    }

    /// <summary>
    /// Returns a <see cref="TermVectorsReader"/> to read term vectors.
    /// </summary>
    public abstract TermVectorsReader GetVectorsReader(Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, IOContext context);
    /// <summary>
    /// Returns a <see cref="TermVectorsWriter"/> to write term vectors.
    /// </summary>
    public abstract TermVectorsWriter GetVectorsWriter(Directory directory, SegmentInfo segmentInfo, IOContext context);
}
