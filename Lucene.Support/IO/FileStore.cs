namespace Lucene.Support;

public abstract class FileStore
{
    public abstract V GetFileStoreAttributeView<V>(Type type)
        where V : FileStoreAttributeView;
    public abstract long TotalSpace { get; }
    public abstract long UnallocatedSpace { get; }
    public abstract long UsableSpace { get; }
    public abstract bool IsReadOnly { get; }
    public abstract bool SupportsFileAttributeView(string type);
    public abstract bool SupportsFileAttributeView(Type type);
    public abstract string Type { get; }
    public abstract string Name { get; }
    public abstract object GetAttribute(string attribute);
    public abstract int BlockSize { get; }
}
