using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class FSUtils
{
    public static FileSystemInfo GetFileName(this FileSystemInfo di)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.GetFileName();
        return new DirectoryInfo(di.Name);
    }
    public static FileSystemInfo Resolve(this FileSystemInfo di, string name)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.Resolve(name);
        return new DirectoryInfo(Path.Combine(di.FullName, name));
    }
    public static FileSystemInfo Resolve(this FileSystemInfo di, FileSystemInfo name)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.Resolve(name);

        return Resolve(di, name.ToString());
    }
    
    public static FileSystemInfo ToRealPath(this FileSystemInfo di, params LinkOption[] options)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.ToRealPath(options);
        if (!Files.Exists(di))
            throw new FileNotFoundException(di.FullName);
        return new DirectoryInfo(di.FullName);
    }
    public static FileSystemInfo ToAbsolutePath(this FileSystemInfo di)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.ToAbsolutePath();
        return new DirectoryInfo(di.FullName);
    }
    public static bool IsAbsolute(this FileSystemInfo di)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.IsAbsolute();

        return di.ToString() == di.FullName;
    }
    public static FileSystemInfo Normalize(this FileSystemInfo di)
    {
        return new DirectoryInfo(di.ToUri().LocalPath);
    }
    public static FileSystemInfo Relativize(this FileSystemInfo di, FileSystemInfo other)
    {
        return new DirectoryInfo(Path.GetRelativePath(di.FullName, di.FullName));
    }
    public static int CompareTo(this FileSystemInfo di, FileSystemInfo other)
    {
        throw new NotImplementedException();
    }
    public static FileInfo ToFile(this FileSystemInfo di)
    {
        throw new NotImplementedException();
    }
    public static IEnumerator<System.IO.FileSystemInfo> GetEnumerator(this FileSystemInfo di)
    {
        throw new NotImplementedException();
    }
    public static WatchKey Register(this FileSystemInfo di, WatchService watcher, Kind<object>[] events, params Modifier[] modifiers)
    {
        throw new NotImplementedException();
    }
    public static WatchKey Register(this FileSystemInfo di, WatchService watcher, params Kind<object>[] events)
    {
        throw new NotImplementedException();
    }
    public static FileSystem GetFileSystem(this FileSystemInfo di)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.GetFileSystem();
        return FileSystems.GetDefault();
    }
    public static Uri ToUri(this FileSystemInfo di)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.ToUri();
        return new Uri(new Uri("file://"), di.FullName);
    }
    public static bool EndsWith(this FileSystemInfo di, string other)
    {
        throw new NotImplementedException();
    }
    public static bool EndsWith(this FileSystemInfo di, FileSystemInfo other)
    {
        throw new NotImplementedException();
    }
    public static bool StartsWith(this FileSystemInfo di, string other)
    {
        throw new NotImplementedException();
    }
    public static bool StartsWith(this FileSystemInfo di, FileSystemInfo other)
    {
        throw new NotImplementedException();
    }
    public static FileSystemInfo GetName(this FileSystemInfo di)
    {
        throw new NotImplementedException();
    }
    public static FileSystemInfo GetName(this FileSystemInfo di, int index)
    {
        throw new NotImplementedException();
    }
    public static FileSystemInfo Subpath(this FileSystemInfo di, int start, int end)
    {
        throw new NotImplementedException();
    }
    public static FileSystemInfo ResolveSibling(this FileSystemInfo di, string other)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.ResolveSibling(other);
        var parent = di.GetParent();
        if (parent is null)
            return new DirectoryInfo(other);
        return parent.Resolve(other);
    }
    public static FileSystemInfo ResolveSibling(this FileSystemInfo di, FileSystemInfo other)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.ResolveSibling(other);
        var parent = di.GetParent();
        if (parent is null)
            return other;
        return parent.Resolve(other.Name);
    }
    public static int GetNameCount(this FileSystemInfo di)
    {
        throw new NotImplementedException();
    }
    public static FileSystemInfo? GetParent(this FileSystemInfo di)
    {
        if (di is DummyFileSystemInfo dfs)
            return dfs.GetParent();
        var path = di.FullName;
        var root = Path.GetPathRoot(path);
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        if (string.IsNullOrEmpty(trimmed) || (root is not null && string.Equals(trimmed, Path.TrimEndingDirectorySeparator(root), StringComparison.Ordinal)))
            return null;
        var parent = Path.GetDirectoryName(trimmed);
        return parent is null ? null : new DirectoryInfo(parent);
    }
    public static FileSystemInfo GetRoot(this FileSystemInfo di)
    {
        throw new NotImplementedException();
    }
}
