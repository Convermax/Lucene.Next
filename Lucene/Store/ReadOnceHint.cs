namespace Lucene.Store;

/// <summary>
/// A <see cref="Lucene.Store.IOContext.IFileOpenHint"/> indicating the file will only be read once, by a single thread
/// </summary>
public enum ReadOnceHint
{
    INSTANCE
}
