using Lucene.Index;
using Lucene.Store;

namespace Lucene.Codecs;

public abstract class SegmentInfoFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SegmentInfoFormat()
    {
    }

    /// <summary>
    /// Read {@link SegmentInfo} data from a directory.
    /// </summary>
    /// <param name = "directory">directory to read from</param>
    /// <param name = "segmentName">name of the segment to read</param>
    /// <param name = "segmentID">expected identifier for the segment</param>
    /// <returns>infos instance to be populated with data</returns>
    /// <exception cref = "IOException">If an I/O error occurs</exception>
    public abstract SegmentInfo Read(Directory directory, string segmentName, byte[] segmentID, IOContext context);
    /// <summary>
    /// Write {@link SegmentInfo} data. The codec must add its SegmentInfo filename(s) to {@code info}
    /// before doing i/o.
    /// </summary>
    /// <exception cref = "IOException">If an I/O error occurs</exception>
    public abstract void Write(Directory dir, SegmentInfo info, IOContext ioContext);
}
