using Lucene.Index;

namespace Lucene.Codecs;

public abstract class FieldInfosFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected FieldInfosFormat()
    {
    }

    /// <summary>
    /// Read the {@link FieldInfos} previously written with {@link #write}.
    /// </summary>
    public abstract FieldInfos Read(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, Lucene.Store.IOContext iocontext);
    /// <summary>
    /// Writes the provided {@link FieldInfos} to the directory.
    /// </summary>
    public abstract void Write(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, Lucene.Store.IOContext context);
}
