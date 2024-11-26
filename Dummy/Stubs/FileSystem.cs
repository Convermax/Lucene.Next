

namespace System;
public abstract class FileSystem : IDisposable
{
    public abstract void Dispose();

    public abstract IEnumerable<FileStore> GetFileStores();

    public abstract DirectoryInfo GetPath(string first, params string[] more);
    public abstract PathMatcher GetPathMatcher(string syntaxAndPattern);

    public abstract IEnumerable<DummyDirectoryInfo> GetRootDirectories();

    public abstract string GetSeparator();

    public abstract UserPrincipalLookupService GetUserPrincipalLookupService();

    public abstract bool IsOpen();

    public abstract bool IsReadOnly();

    public abstract WatchService NewWatchService();

    public abstract FileSystemProvider Provider();

    public abstract HashSet<string> SupportedFileAttributeViews();
}