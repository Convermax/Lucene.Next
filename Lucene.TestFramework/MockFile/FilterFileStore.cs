namespace Lucene.Tests.MockFile;

public class FilterFileStore : FileStore
{
    /// <summary>
    /// The underlying {@code FileStore} instance.
    /// </summary>
    protected readonly FileStore @delegate;
    /// <summary>
    /// URI scheme used for this instance.
    /// </summary>
    protected readonly string scheme;
    /// <summary>
    /// Construct a {@code FilterFileStore} based on the specified base store.
    /// </summary>
    /// <param name = "delegate">specified base store.</param>
    /// <param name = "scheme">URI scheme identifying this instance.</param>
    public FilterFileStore(FileStore @delegate, string scheme)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
        this.scheme = Objects.RequireNonNull(scheme);
    }

    public override string Name => @delegate.Name;

    public override string Type => @delegate.Type;

    public override string ToString()
    {
        return @delegate.ToString();
    }

    public override bool IsReadOnly => @delegate.IsReadOnly;

    public override long TotalSpace => @delegate.TotalSpace;

    public override long UsableSpace => @delegate.UsableSpace;

    public override long UnallocatedSpace => @delegate.UnallocatedSpace;

    public override bool SupportsFileAttributeView(Type type)
    {
        return @delegate.SupportsFileAttributeView(type);
    }

    public override bool SupportsFileAttributeView(string name)
    {
        return @delegate.SupportsFileAttributeView(name);
    }

    public override V GetFileStoreAttributeView<V>(Type type)
    {
        return @delegate.GetFileStoreAttributeView<V>(type);
    }

    public override object GetAttribute(string attribute)
    {
        return @delegate.GetAttribute(attribute);
    }

    public override int BlockSize => @delegate.BlockSize;
}
