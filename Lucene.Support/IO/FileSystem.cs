namespace Lucene.Support;

public abstract class FileSystem : IDisposable
{
    public abstract void Dispose();

    public abstract IEnumerable<FileStore> FileStores { get; }

    public abstract FileSystemInfo GetPath(string first, params string[] more);
    public abstract PathMatcher GetPathMatcher(string syntaxAndPattern);

    public abstract IEnumerable<FileSystemInfo> RootDirectories { get; }

    public abstract string Separator { get; }

    public abstract UserPrincipalLookupService UserPrincipalLookupService { get; }

    public abstract bool IsOpen { get; }

    public abstract bool IsReadOnly { get; }

    public abstract WatchService NewWatchService();

    public abstract FileSystemProvider Provider { get; }

    public abstract HashSet<string> SupportedFileAttributeViews { get; }
}
