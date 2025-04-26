using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace System;

public abstract class DummyDirectoryInfo
{
    public  static implicit operator DirectoryInfo(DummyDirectoryInfo d) =>
        (d as ReallyDummyDirInfo).d;
    public  static implicit operator DummyDirectoryInfo(DirectoryInfo d) =>
        new ReallyDummyDirInfo(d);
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

internal class ReallyDummyDirInfo : DummyDirectoryInfo
{
    internal DirectoryInfo d;

    public ReallyDummyDirInfo(DirectoryInfo d)
    {
        this.d = d;
    }

    public override int CompareTo(DirectoryInfo other)
    {
        throw new NotImplementedException();
    }

    public override bool EndsWith(DirectoryInfo other)
    {
        throw new NotImplementedException();
    }

    public override IEnumerator<DirectoryInfo> GetEnumerator()
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo GetFileName()
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo GetName(int index)
    {
        throw new NotImplementedException();
    }

    public override int GetNameCount()
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo GetParent()
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo GetRoot()
    {
        throw new NotImplementedException();
    }

    public override bool IsAbsolute()
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo Normalize()
    {
        throw new NotImplementedException();
    }

    public override WatchKey Register(WatchService watcher, Kind<object>[] events, params Modifier[] modifiers)
    {
        throw new NotImplementedException();
    }

    public override WatchKey Register(WatchService watcher, params Kind<object>[] events)
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo Relativize(DirectoryInfo other)
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo Resolve(DirectoryInfo name)
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo ResolveSibling(DirectoryInfo other)
    {
        throw new NotImplementedException();
    }

    public override bool StartsWith(DirectoryInfo other)
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo Subpath(int start, int end)
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo ToAbsolutePath()
    {
        throw new NotImplementedException();
    }

    public override FileInfo ToFile()
    {
        throw new NotImplementedException();
    }

    public override DirectoryInfo ToRealPath(LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public override Uri ToUri()
    {
        throw new NotImplementedException();
    }
}