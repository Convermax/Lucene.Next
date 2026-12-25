namespace Lucene.Support;

public class FileSystems
{
    public static FileSystem Default => new DefaultFileSystem();

    private class DefaultFileSystem : FileSystem
    {
        public override void Dispose()
        {
        }

        public override IEnumerable<FileStore> FileStores
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override FileSystemInfo GetPath(string first, params string[] more)
        {
            if (more.Length == 0)
                return new DirectoryInfo(first);
            throw new NotImplementedException();
        }

        public override PathMatcher GetPathMatcher(string syntaxAndPattern)
        {
            throw new NotImplementedException();
        }

        public override IEnumerable<FileSystemInfo> RootDirectories
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override string Separator
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override UserPrincipalLookupService UserPrincipalLookupService
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override bool IsOpen
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override bool IsReadOnly
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override WatchService NewWatchService()
        {
            throw new NotImplementedException();
        }

        public override FileSystemProvider Provider => new FileSystemProvider();

        public override HashSet<string> SupportedFileAttributeViews
        {
            get
            {
                throw new NotImplementedException();
            }
        }
    }
}
