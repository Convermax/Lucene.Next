using Lucene.Index;

namespace Lucene.Codecs;

public abstract class TermVectorsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectorsFormat()
    {
    }

    /// <summary>
    /// Returns a {@link TermVectorsReader} to read term vectors.
    /// </summary>
    public abstract TermVectorsReader VectorsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Lucene.Store.IOContext context);
    /// <summary>
    /// Returns a {@link TermVectorsWriter} to write term vectors.
    /// </summary>
    public abstract TermVectorsWriter VectorsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, Lucene.Store.IOContext context);
}
