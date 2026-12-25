namespace Lucene.Support;

public abstract class VirtualFileSystemInfo : FileSystemInfo
{
    public abstract bool IsAbsolute { get; }
    public virtual FileSystemInfo Resolve(string name)
    {
        return Resolve(FileSystem.GetPath(name));
    }

    public abstract FileSystemInfo Resolve(FileSystemInfo name);
    public abstract FileSystemInfo GetName(int index);
    public abstract FileSystemInfo Subpath(int start, int end);
    public abstract FileSystemInfo ResolveSibling(FileSystemInfo other);
    public virtual FileSystemInfo ResolveSibling(string other)
    {
        return ResolveSibling(FileSystem.GetPath(other));
    }

    public abstract int NameCount { get; }
    public abstract FileSystemInfo Parent { get; }
    public abstract FileSystemInfo Root { get; }
    public abstract FileSystemInfo FileName { get; }
    public abstract FileSystemInfo Normalize();
    public abstract FileSystemInfo Relativize(FileSystemInfo other);
    public abstract WatchKey Register(WatchService watcher, Kind<object>[] events, params Modifier[] modifiers);
    public abstract WatchKey Register(WatchService watcher, params Kind<object>[] events);
    public abstract Uri ToUri();
    public virtual bool EndsWith(string other)
    {
        throw new NotImplementedException();
    }

    public abstract bool EndsWith(FileSystemInfo other);
    public virtual bool StartsWith(string other)
    {
        throw new NotImplementedException();
    }

    public abstract bool StartsWith(FileSystemInfo other);
    public abstract IEnumerator<System.IO.FileSystemInfo> GetEnumerator();
    public abstract int CompareTo(FileSystemInfo other);
    public abstract FileInfo ToFile();
    public abstract FileSystemInfo ToRealPath(LinkOption[] options);
    public abstract FileSystemInfo ToAbsolutePath();
    public abstract FileSystem FileSystem { get; }

    public override bool Exists => new DirectoryInfo(FullName).Exists;
    public override string Name => throw new NotImplementedException();
    public override void Delete()
    {
        throw new NotImplementedException();
    }

    public override string FullName => ToAbsolutePath().ToString();
}
