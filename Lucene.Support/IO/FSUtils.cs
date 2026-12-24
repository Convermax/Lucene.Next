namespace Lucene.Support;

public static class FSUtils
{
    public static FileSystemInfo GetFileName(this FileSystemInfo di)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.GetFileName();
        if (di.IsAbsolute())
        {
            string full = di.FullName;
            string? root = Path.GetPathRoot(full);
            string trimmed = Path.TrimEndingDirectorySeparator(full);
            if (string.IsNullOrEmpty(trimmed) || (root is not null && string.Equals(trimmed, Path.TrimEndingDirectorySeparator(root), StringComparison.Ordinal)))
                return null!;
        }
        return new DirectoryInfo(di.Name);
    }

    public static FileSystemInfo Resolve(this FileSystemInfo di, string name)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.Resolve(name);
        return new DirectoryInfo(Path.Combine(di.FullName, name));
    }

    public static FileSystemInfo Resolve(this FileSystemInfo di, FileSystemInfo name)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.Resolve(name);

        return Resolve(di, name.ToString());
    }

    public static FileSystemInfo ToRealPath(this FileSystemInfo di, params LinkOption[] options)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.ToRealPath(options);
        if (!Files.Exists(di))
            throw new FileNotFoundException(di.FullName);
        return new DirectoryInfo(RealPath(di.FullName));
    }

    // Without the links in it: NativeFSLockFactory knows by the path which indexes this process has locked
    private static string RealPath(string path)
    {
        string real = Path.GetPathRoot(path)!;
        foreach (string part in path[real.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            string next = Path.Combine(real, part);
            FileSystemInfo entry = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            real = entry.ResolveLinkTarget(returnFinalTarget: true) is { } target ? RealPath(target.FullName) : next;
        }

        return real;
    }

    public static FileSystemInfo ToAbsolutePath(this FileSystemInfo di)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.ToAbsolutePath();
        return new DirectoryInfo(di.FullName);
    }

    public static bool IsAbsolute(this FileSystemInfo di)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.IsAbsolute();

        return Path.IsPathFullyQualified(di.ToString());
    }

    public static FileSystemInfo Normalize(this FileSystemInfo di)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.Normalize();
        return new DirectoryInfo(Path.GetFullPath(di.FullName));
    }

    public static FileSystemInfo Relativize(this FileSystemInfo di, FileSystemInfo other)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.Relativize(other);
        string from = Path.GetFullPath(di.FullName);
        string to = Path.GetFullPath(other.FullName);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Path.GetPathRoot(from), Path.GetPathRoot(to), comparison))
            throw new ArgumentException("'other' has different root");
        return new DirectoryInfo(Path.GetRelativePath(from, to));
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
        if (di is VirtualFileSystemInfo dfs)
            return dfs.GetFileSystem();
        return FileSystems.GetDefault();
    }

    public static Uri ToUri(this FileSystemInfo di)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.ToUri();
        string full = Path.GetFullPath(di.FullName).Replace('\\', '/');
        if (!full.StartsWith('/'))
            full = "/" + full;
        var parts = full.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0)
                continue;
            if (OperatingSystem.IsWindows() && i == 1 && parts[i].Length == 2 && parts[i][1] == ':')
                continue;
            parts[i] = Uri.EscapeDataString(parts[i]);
        }
        return new Uri("file://" + string.Join('/', parts));
    }

    public static bool EndsWith(this FileSystemInfo di, FileSystemInfo other)
    {
        throw new NotImplementedException();
    }

    public static bool StartsWith(this FileSystemInfo di, FileSystemInfo other)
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
        if (di is VirtualFileSystemInfo dfs)
            return dfs.ResolveSibling(other);
        var parent = di.GetParent();
        if (parent is null)
            return new DirectoryInfo(other);
        return parent.Resolve(other);
    }

    public static FileSystemInfo ResolveSibling(this FileSystemInfo di, FileSystemInfo other)
    {
        if (di is VirtualFileSystemInfo dfs)
            return dfs.ResolveSibling(other);
        if (other.IsAbsolute())
            return other;
        var parent = di.GetParent();
        if (parent is null)
            return other;
        return parent.Resolve(other.ToString());
    }

    public static int GetNameCount(this FileSystemInfo di)
    {
        throw new NotImplementedException();
    }

    public static FileSystemInfo? GetParent(this FileSystemInfo di)
    {
        if (di is VirtualFileSystemInfo dfs)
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
