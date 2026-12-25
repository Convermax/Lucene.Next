using Lucene.Store;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// Format for live/deleted documents
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class LiveDocsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected LiveDocsFormat()
    {
    }

    /// <summary>
    /// Read live docs bits.
    /// </summary>
    public abstract IBits ReadLiveDocs(Directory dir, SegmentCommitInfo info, IOContext context);
    /// <summary>
    /// Persist live docs bits. Use <c>SegmentCommitInfo.GetNextDelGen</c> to determine the generation
    /// of the deletes file you should write to.
    /// </summary>
    public abstract void WriteLiveDocs(IBits bits, Directory dir, SegmentCommitInfo info, int newDelCount, IOContext context);
    /// <summary>
    /// Records all files in use by this <see cref="SegmentCommitInfo"/> into the files argument.
    /// </summary>
    public abstract void Files(SegmentCommitInfo info, ICollection<string> files);
}
