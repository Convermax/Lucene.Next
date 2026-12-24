namespace Lucene.Tests.MockFile;

public class FilterDirectoryStream : DirectoryStream<FileSystemInfo>
{
    /// <summary>
    /// The underlying {@code DirectoryStream} instance.
    /// </summary>
    protected readonly DirectoryStream<FileSystemInfo> @delegate;
    /// <summary>
    /// The underlying {@code FileSystem} instance.
    /// </summary>
    protected readonly FilterFileSystem fileSystem;
    /// <summary>
    /// Construct a {@code FilterDirectoryStream} based on the specified base stream.
    ///
    /// <p>Note that base stream is closed if this stream is closed.
    /// </summary>
    /// <param name = "delegate">specified base stream.</param>
    public FilterDirectoryStream(DirectoryStream<FileSystemInfo> @delegate, FilterFileSystem fileSystem)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
        this.fileSystem = Objects.RequireNonNull(fileSystem);
    }

    public override void Dispose()
    {
        @delegate.Dispose();
    }

    public override IEnumerator<FileSystemInfo> GetEnumerator()
    {
        IEnumerator<FileSystemInfo> delegateIterator = @delegate.GetEnumerator();
        return new AnonymousIEnumerator(this, delegateIterator);
    }

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<FileSystemInfo>, IEnumerator<FileSystemInfo>
    {
        public override bool HasNext()
        {
            return delegateIterator.HasNext();
        }

        public override FileSystemInfo Next()
        {
            return this.pclass.fileSystem.parent.WrapPath(delegateIterator.Next());
        }

        //public void Remove()
        //{
        //    delegateIterator.Remove();
        //}

        private readonly FilterDirectoryStream pclass;
        private readonly IPeekableEnumerator<FileSystemInfo> delegateIterator;
        public AnonymousIEnumerator(FilterDirectoryStream pclass, IEnumerator<FileSystemInfo> delegateIterator)
        {
            this.pclass = pclass;
            this.delegateIterator = delegateIterator.AsPeekable();
        }
    }
}
