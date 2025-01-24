using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class FileSystems
{
    public static FileSystem GetDefault()
    {
        return new DefaultFileSystem();
    }

    private class DefaultFileSystem : FileSystem
    {
        public override void Dispose()
        {
            throw new NotImplementedException();
        }

        public override IEnumerable<FileStore> GetFileStores()
        {
            throw new NotImplementedException();
        }

        public override DirectoryInfo GetPath(string first, params string[] more)
        {
            if (more.Length == 0)
                return new DirectoryInfo(first);
            throw new NotImplementedException();
        }

        public override PathMatcher GetPathMatcher(string syntaxAndPattern)
        {
            throw new NotImplementedException();
        }

        public override IEnumerable<DummyDirectoryInfo> GetRootDirectories()
        {
            throw new NotImplementedException();
        }

        public override string GetSeparator()
        {
            throw new NotImplementedException();
        }

        public override UserPrincipalLookupService GetUserPrincipalLookupService()
        {
            throw new NotImplementedException();
        }

        public override bool IsOpen()
        {
            throw new NotImplementedException();
        }

        public override bool IsReadOnly()
        {
            throw new NotImplementedException();
        }

        public override WatchService NewWatchService()
        {
            throw new NotImplementedException();
        }

        public override FileSystemProvider Provider()
        {
            return new FileSystemProvider();
        }

        public override HashSet<string> SupportedFileAttributeViews()
        {
            throw new NotImplementedException();
        }
    }
}
