namespace Lucene.Support;

public class FileSystemProvider
{
    internal static readonly FileSystemProvider Default = new();

    public virtual void CheckAccess(FileSystemInfo path, AccessMode[] modes)
    {
        if (!File.Exists(path.FullName) && !Directory.Exists(path.FullName))
            throw new FileNotFoundException(path.FullName);
    }

    public virtual void Copy(FileSystemInfo source, FileSystemInfo target, CopyOption[] options)
    {
        bool overwrite = options.Any(o => o is Files.StandardCopyOptionWrapper { Option: StandardCopyOption.REPLACE_EXISTING });
        Files.WithJavaErrors(target, () =>
        {
            if (Directory.Exists(source.FullName))
            {
                if (File.Exists(target.FullName) || Directory.Exists(target.FullName))
                {
                    if (!overwrite)
                        throw new FileAlreadyExistsException($"File already exists {target.FullName}");
                    if (Directory.Exists(target.FullName))
                        return;
                    File.Delete(target.FullName);
                }
                Directory.CreateDirectory(target.FullName);
                return;
            }
            File.Copy(source.FullName, target.FullName, overwrite);
        });
    }

    public virtual void CreateDirectory(FileSystemInfo path, FileAttribute<object>[] attrs)
    {
        string full = path.FullName;
        if (Directory.Exists(full) || File.Exists(full))
            throw new FileAlreadyExistsException($"File already exists {full}");
        string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(full));
        if (parent is not null && !Directory.Exists(parent))
            throw new FileNotFoundException(parent);
        Files.WithJavaErrors(path, () => Directory.CreateDirectory(full));
    }

    public virtual void CreateLink(FileSystemInfo link, FileSystemInfo existing)
    {
        Files.CreateHardLink(link, existing);
    }

    public virtual void CreateSymbolicLink(FileSystemInfo link, FileSystemInfo target, FileAttribute<object>[] attrs)
    {
        File.CreateSymbolicLink(link.FullName, target.FullName);
    }

    public virtual void Delete(FileSystemInfo path)
    {
        if (!DeleteIfExists(path))
            throw new FileNotFoundException(path.FullName);
    }

    public virtual bool DeleteIfExists(FileSystemInfo path)
    {
        string full = path.FullName;
        if (File.Exists(full) || new FileInfo(full).LinkTarget is not null)
        {
            Files.WithJavaErrors(path, () => File.Delete(full));
            return true;
        }
        if (Directory.Exists(full) || new DirectoryInfo(full).LinkTarget is not null)
        {
            Files.WithJavaErrors(path, () => Directory.Delete(full));
            return true;
        }
        return false;
    }

    public virtual FileAttributeView GetFileAttributeView(FileSystemInfo path, Type type, LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileStore GetFileStore(FileSystemInfo path)
    {
        throw new NotImplementedException();
    }

    public virtual FileSystemInfo GetPath(Uri uri)
    {
        return new DirectoryInfo(uri.LocalPath);
    }

    public virtual bool IsHidden(FileSystemInfo path)
    {
        return File.GetAttributes(path.FullName).HasFlag(FileAttributes.Hidden);
    }

    public virtual bool IsSameFile(FileSystemInfo path, FileSystemInfo other)
    {
        if (string.Equals(Path.GetFullPath(path.FullName), Path.GetFullPath(other.FullName), StringComparison.Ordinal))
            return true;
        var k1 = new BasicFileAttributes(new FileInfo(path.FullName)).FileKey();
        var k2 = new BasicFileAttributes(new FileInfo(other.FullName)).FileKey();
        return k1 is not null && k1.Equals(k2);
    }

    public virtual void Move(FileSystemInfo source, FileSystemInfo target, CopyOption[] options)
    {
        // The JDK replaces an existing target on an atomic move too, on Windows and on Unix.
        bool overwrite = options.Any(o => o is Files.StandardCopyOptionWrapper { Option: StandardCopyOption.REPLACE_EXISTING or StandardCopyOption.ATOMIC_MOVE });
        Files.WithJavaErrors(target, () =>
        {
            if (Directory.Exists(source.FullName))
            {
                if (File.Exists(target.FullName) || Directory.Exists(target.FullName))
                {
                    if (!overwrite)
                        throw new FileAlreadyExistsException($"File already exists {target.FullName}");
                    if (Directory.Exists(target.FullName))
                        Directory.Delete(target.FullName);
                    else
                        File.Delete(target.FullName);
                }
                Directory.Move(source.FullName, target.FullName);
                return;
            }
            File.Move(source.FullName, target.FullName, overwrite);
        });
    }

    public virtual AsynchronousFileChannel NewAsynchronousFileChannel(FileSystemInfo path, HashSet<OpenOption> options, ExecutorService? executor, FileAttribute<object>[] attrs)
    {
        return new AsynchronousFileChannelImpl(Files.OpenStream(path, options.ToArray(), FileShare.ReadWrite, useAsync: true));
    }

    public virtual SeekableByteChannel NewByteChannel(FileSystemInfo path, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        return new FileStreamSeekableByteChannel(Files.OpenStream(path, options.ToArray(), FileShare.ReadWrite));
    }

    public virtual DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo path, Filter<FileSystemInfo> filter)
    {
        var entries = Files.WithJavaErrors(path, () => new DirectoryInfo(path.ToUri().LocalPath).GetFileSystemInfos("*"))
            .Where(e => filter is null || filter.Accept(e))
            .ToList();
        return new DirectoryStream<FileSystemInfo>(entries);
    }

    public virtual FileChannel NewFileChannel(FileSystemInfo path, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        return FileChannel.OpenDefault(path, options.ToArray());
    }

    public virtual Stream NewInputStream(FileSystemInfo path, OpenOption[] options)
    {
        return Files.OpenStream(path, options, FileShare.ReadWrite, bufferSize: 0);
    }

    public virtual Stream NewOutputStream(FileSystemInfo path, params OpenOption[] options)
    {
        if (options.Length == 0)
            return Files.OpenStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        return Files.OpenStream(path, options, FileShare.Read);
    }

    public virtual V GetFileAttributeView<V>(System.IO.FileSystemInfo path, Type type, params LinkOption[] options)
        where V : FileAttributeView
    {
        throw new NotImplementedException();
    }

    public virtual A ReadAttributes<A>(FileSystemInfo path, Type type, LinkOption[] options)
        where A : BasicFileAttributes
    {
        CheckAccess(path, Array.Empty<AccessMode>());
        return (A)new BasicFileAttributes(new FileInfo(path.FullName));
    }

    public virtual Dictionary<string, object> ReadAttributes(System.IO.FileSystemInfo path, string attributes, params LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileSystemInfo ReadSymbolicLink(FileSystemInfo path)
    {
        throw new NotImplementedException();
    }

    public virtual void SetAttribute(FileSystemInfo path, string attribute, object value, LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileSystem GetFileSystem(Uri uri)
    {
        return FileSystems.GetDefault();
    }
}
