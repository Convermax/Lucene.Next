using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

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
    public abstract Bits ReadLiveDocs(Lucene.Store.Directory dir, SegmentCommitInfo info, Lucene.Store.IOContext context);
    /// <summary>
    /// Persist live docs bits. Use {@link SegmentCommitInfo#getNextDelGen} to determine the generation
    /// of the deletes file you should write to.
    /// </summary>
    public abstract void WriteLiveDocs(Bits bits, Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Lucene.Store.IOContext context);
    /// <summary>
    /// Records all files in use by this {@link SegmentCommitInfo} into the files argument.
    /// </summary>
    public abstract void Files(SegmentCommitInfo info, ICollection<string> files);
}
