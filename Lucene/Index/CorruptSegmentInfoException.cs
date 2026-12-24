using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Thrown when a single segment's <c>_N.si</c> file cannot be read, because it is missing or
/// corrupt, while the commit point that references it parsed far enough to name the segment.
/// </para>
/// <para>
/// Unlike a plain <see cref="CorruptIndexException"/>, this carries the name of the affected segment, so a caller such as <see cref="CheckIndex"/> can report which segment is
/// broken rather than only that something was. The root cause is always attached, since it is what
/// names the file on disk.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class CorruptSegmentInfoException : CorruptIndexException
{
    /// <summary>
    /// Name of the segment whose <c>.si</c> file could not be read.
    /// </summary>
    private readonly string segmentName;

    /// <summary>
    /// Create an exception naming the segment whose <c>.si</c> could not be read.
    /// </summary>
    /// <param name="segmentName">name of the affected segment, must not be null</param>
    /// <param name="message">description of what went wrong</param>
    /// <param name="input">the input being read when the failure was detected</param>
    /// <param name="cause">the underlying failure, must not be null</param>
    public CorruptSegmentInfoException(string segmentName, string message, DataInput input, Exception cause) : base(message, input, Objects.RequireNonNull(cause))
    {
        this.segmentName = Objects.RequireNonNull(segmentName);
    }

    /// <summary>
    /// Returns the name of the segment whose <c>.si</c> file could not be read.
    /// </summary>
    public virtual string GetSegmentName()
    {
        return segmentName;
    }
}
