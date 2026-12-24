using Lucene.Store;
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
    public abstract FieldInfos Read(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, IOContext iocontext);
    /// <summary>
    /// Writes the provided {@link FieldInfos} to the directory.
    /// </summary>
    public abstract void Write(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, IOContext context);
}
