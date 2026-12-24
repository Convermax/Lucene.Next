using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Encodes/decodes <see cref="FieldInfos"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FieldInfosFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected FieldInfosFormat()
    {
    }

    /// <summary>
    /// Read the <see cref="FieldInfos"/> previously written with <see cref="Write"/>.
    /// </summary>
    public abstract FieldInfos Read(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, IOContext iocontext);
    /// <summary>
    /// Writes the provided <see cref="FieldInfos"/> to the directory.
    /// </summary>
    public abstract void Write(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, IOContext context);
}
