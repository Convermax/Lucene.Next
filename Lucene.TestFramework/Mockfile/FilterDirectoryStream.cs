using J2N;

namespace Lucene.Tests.Mockfile;

public class FilterDirectoryStream : DirectoryStream<System.IO.FileSystemInfo>
{
    /// <summary>
    /// The underlying {@code DirectoryStream} instance.
    /// </summary>
    protected readonly DirectoryStream<System.IO.FileSystemInfo> @delegate;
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
    public FilterDirectoryStream(DirectoryStream<System.IO.FileSystemInfo> @delegate, FilterFileSystem fileSystem)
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
        IEnumerator<System.IO.FileSystemInfo> delegateIterator = @delegate.GetEnumerator();
        return new AnonymousIEnumerator(this, delegateIterator);
    }

    private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<FileSystemInfo>, IEnumerator<FileSystemInfo>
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
        private readonly IPeekableEnumerator<System.IO.FileSystemInfo> delegateIterator;
        public AnonymousIEnumerator(FilterDirectoryStream pclass, IEnumerator<System.IO.FileSystemInfo> delegateIterator)
        {
            this.pclass = pclass;
            this.delegateIterator = delegateIterator.AsPeekable();
        }
    }
}
