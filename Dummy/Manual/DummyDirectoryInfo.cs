using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace System;

public abstract class DummyDirectoryInfo
{
    public  static implicit operator DirectoryInfo(DummyDirectoryInfo d) =>
        throw new NotImplementedException();
    public  static implicit operator DummyDirectoryInfo(DirectoryInfo d) =>
        throw new NotImplementedException();
    public abstract bool IsAbsolute();
    public virtual DirectoryInfo Resolve(string name)
    {
        throw new NotImplementedException();
    }
    public abstract DirectoryInfo Resolve(DirectoryInfo name);
    public abstract DirectoryInfo GetName(int index);
    public abstract DirectoryInfo Subpath(int start, int end);
    public abstract DirectoryInfo ResolveSibling(DirectoryInfo other);
    public virtual DirectoryInfo ResolveSibling(string other)
    {
        throw new NotImplementedException();
    }
    public abstract int GetNameCount();
    public abstract DirectoryInfo GetParent();
    public abstract  DirectoryInfo GetRoot();
    public abstract DirectoryInfo GetFileName();
    public abstract DirectoryInfo Normalize();
    public abstract DirectoryInfo Relativize(DirectoryInfo other);
    public abstract WatchKey Register(WatchService watcher, Kind<object>[] events, params Modifier[] modifiers);
    public abstract WatchKey Register(WatchService watcher, params Kind<object>[] events);
    public abstract Uri ToUri();
    public virtual bool EndsWith(string other)
    {
        throw new NotImplementedException();
    }
    public abstract bool EndsWith(DirectoryInfo other);
    public virtual bool StartsWith(string other)
    {
        throw new NotImplementedException();
    }
    public abstract bool StartsWith(DirectoryInfo other);
    public abstract IEnumerator<System.IO.DirectoryInfo> GetEnumerator();
    public abstract int CompareTo(DirectoryInfo other);
    public abstract FileInfo ToFile();
    public abstract DirectoryInfo ToRealPath(LinkOption[] options);
    public abstract DirectoryInfo ToAbsolutePath();
}
