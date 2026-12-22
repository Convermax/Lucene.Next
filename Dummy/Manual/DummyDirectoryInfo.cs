using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace J2N;

public abstract class DummyFileSystemInfo: FileSystemInfo
{
    public abstract bool IsAbsolute();
    public virtual FileSystemInfo Resolve(string name)
    {
        return Resolve(GetFileSystem().GetPath(name));
    }
    public abstract FileSystemInfo Resolve(FileSystemInfo name);
    public abstract FileSystemInfo GetName(int index);
    public abstract FileSystemInfo Subpath(int start, int end);
    public abstract FileSystemInfo ResolveSibling(FileSystemInfo other);
    public virtual FileSystemInfo ResolveSibling(string other)
    {
        return ResolveSibling(GetFileSystem().GetPath(other));
    }
    public abstract int GetNameCount();
    public abstract FileSystemInfo GetParent();
    public abstract  FileSystemInfo GetRoot();
    public abstract FileSystemInfo GetFileName();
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
    public abstract FileSystem GetFileSystem();


    public override bool Exists => new DirectoryInfo(FullName).Exists;
    public override string Name => throw new NotImplementedException();
    public override void Delete()
    {
        throw new NotImplementedException();
    }

    public override string FullName => ToAbsolutePath().ToString();
}