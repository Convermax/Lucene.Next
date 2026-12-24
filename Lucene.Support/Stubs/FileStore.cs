namespace Lucene.Support;

public abstract class FileStore
{
    public abstract V GetFileStoreAttributeView<V>(Type type)
        where V : FileStoreAttributeView;
    public abstract long GetTotalSpace();
    public abstract long GetUnallocatedSpace();
    public abstract long GetUsableSpace();
    public abstract bool IsReadOnly();
    public abstract bool SupportsFileAttributeView(string type);
    public abstract bool SupportsFileAttributeView(Type type);
    public abstract string Type();
    public abstract string Name();
    public abstract object GetAttribute(string attribute);
    public abstract int GetBlockSize();
}
