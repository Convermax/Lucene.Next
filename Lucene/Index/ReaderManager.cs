using Lucene.Search;

namespace Lucene.Index;

/// <summary>
/// Utility class to safely share <see cref="DirectoryReader"/> instances across multiple threads, while
/// periodically reopening. This class ensures each reader is closed only once all threads have
/// finished using it.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="SearcherManager"/>
public sealed class ReaderManager : ReferenceManager<DirectoryReader>
{
    /// <summary>
    /// Creates and returns a new ReaderManager from the given <see cref="IndexWriter"/>.
    /// </summary>
    /// <param name="writer">the IndexWriter to open the IndexReader from.</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public ReaderManager(IndexWriter writer) : this(writer, true, false)
    {
    }

    /// <summary>
    /// Expert: creates and returns a new ReaderManager from the given <see cref="IndexWriter"/>, controlling
    /// whether past deletions should be applied.
    /// </summary>
    /// <param name="writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name="applyAllDeletes">If <c>true</c>, all buffered deletes will be applied (made
    ///     visible) in the <see cref="IndexSearcher"/> / <see cref="DirectoryReader"/>. If <c>false</c>, the
    ///     deletes may or may not be applied, but remain buffered (in IndexWriter) so that they will
    ///     be applied in the future. Applying deletes can be costly, so if your app can tolerate
    ///     deleted documents being returned you might gain some performance by passing <c>false</c>. See <see cref="DirectoryReader.OpenIfChanged(DirectoryReader, IndexWriter, bool)"/>.</param>
    /// <param name="writeAllDeletes">If <c>true</c>, new deletes will be forcefully written to index
    ///     files.</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public ReaderManager(IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes)
    {
        current = DirectoryReader.Open(writer, applyAllDeletes, writeAllDeletes);
    }

    /// <summary>
    /// Creates and returns a new ReaderManager from the given <see cref="Lucene.Store.Directory"/>.
    /// </summary>
    /// <param name="dir">the directory to open the DirectoryReader on.</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public ReaderManager(Directory dir)
    {
        current = DirectoryReader.Open(dir);
    }

    /// <summary>
    /// Creates and returns a new ReaderManager from the given already-opened <see cref="DirectoryReader"/>,
    /// stealing the incoming reference.
    /// </summary>
    /// <param name="reader">the directoryReader to use for future reopens</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public ReaderManager(DirectoryReader reader)
    {
        current = reader;
    }

    protected override void DecRef(DirectoryReader reference)
    {
        reference.DecRef();
    }

    protected override DirectoryReader RefreshIfNeeded(DirectoryReader referenceToRefresh)
    {
        return DirectoryReader.OpenIfChanged(referenceToRefresh);
    }

    protected override bool TryIncRef(DirectoryReader reference)
    {
        return reference.TryIncRef();
    }

    protected override int GetRefCount(DirectoryReader reference)
    {
        return reference.GetRefCount();
    }
}
