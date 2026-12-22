

using System.IO;

namespace J2N;
public class FileSystemProvider
{
    public virtual void CheckAccess(FileSystemInfo directoryInfo, AccessMode[] modes)
    {
        if (!File.Exists(directoryInfo.FullName) && !Directory.Exists(directoryInfo.FullName))
            throw new FileNotFoundException(directoryInfo.FullName);
    }

    public virtual void Copy(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2, CopyOption[] options)
    {
        File.Copy(directoryInfo1.FullName, directoryInfo2.FullName, overwrite: false);
    }

    public virtual void CreateDirectory(FileSystemInfo directoryInfo, FileAttribute<object>[] attrs)
    {
        if (Directory.Exists(directoryInfo.FullName) || File.Exists(directoryInfo.FullName))
            throw new IOException("Directory already exists " + directoryInfo.FullName);
        Directory.CreateDirectory(directoryInfo.FullName);
    }

    public virtual void CreateLink(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2)
    {
        Files.CreateHardLink(directoryInfo1, directoryInfo2);
    }

    public virtual void CreateSymbolicLink(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2, FileAttribute<object>[] attrs)
    {
        File.CreateSymbolicLink(directoryInfo1.FullName, directoryInfo2.FullName);
    }

    public virtual void Delete(FileSystemInfo directoryInfo)
    {
        Files.Delete(directoryInfo);
    }

    public virtual bool DeleteIfExists(FileSystemInfo directoryInfo)
    {
        if (File.Exists(directoryInfo.FullName))
        {
            File.Delete(directoryInfo.FullName);
            return true;
        }
        if (Directory.Exists(directoryInfo.FullName))
        {
            Directory.Delete(directoryInfo.FullName);
            return true;
        }
        return false;
    }

    public virtual FileAttributeView GetFileAttributeView(FileSystemInfo directoryInfo, Type type, LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileStore GetFileStore(FileSystemInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual FileSystemInfo GetPath(Uri uri)
    {
        return new DirectoryInfo(uri.LocalPath);
    }

    public virtual bool IsHidden(FileSystemInfo directoryInfo)
    {
        return File.GetAttributes(directoryInfo.FullName).HasFlag(FileAttributes.Hidden);
    }

    public virtual bool IsSameFile(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2)
    {
        if (string.Equals(Path.GetFullPath(directoryInfo1.FullName), Path.GetFullPath(directoryInfo2.FullName), StringComparison.Ordinal))
            return true;
        var k1 = new BasicFileAttributes(new FileInfo(directoryInfo1.FullName)).FileKey();
        var k2 = new BasicFileAttributes(new FileInfo(directoryInfo2.FullName)).FileKey();
        return k1 is not null && k1.Equals(k2);
    }

    public virtual void Move(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2, CopyOption[] options)
    {
        bool overwrite = options.Any(o => o is Files.StandardCopyOptionWrapper w && w.Option == StandardCopyOption.REPLACE_EXISTING);
        File.Move(directoryInfo1.FullName, directoryInfo2.FullName, overwrite);
    }

    public virtual AsynchronousFileChannel NewAsynchronousFileChannel(FileSystemInfo directoryInfo, HashSet<OpenOption> options, ExecutorService? executor, FileAttribute<object>[] attrs)
    {
        var optArr = options.ToArray();
        FileMode mode = optArr.Length == 0 ? FileMode.Open : Files.ToMode(optArr);
        FileAccess access = optArr.Length == 0 ? FileAccess.Read : Files.ToAccess(optArr);
        try
        {
            var stream = new FileStream(directoryInfo.FullName, mode, access, FileShare.ReadWrite, 4096, useAsync: true);
            return new AsynchronousFileChannelImpl(stream);
        }
        catch (IOException ioe) when (Files.IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe) { HResult = ioe.HResult };
        }
    }

    public virtual SeekableByteChannel NewByteChannel(FileSystemInfo directoryInfo, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        var optArr = options.ToArray();
        FileMode mode = optArr.Length == 0 ? FileMode.Open : Files.ToMode(optArr);
        FileAccess access = optArr.Length == 0 ? FileAccess.Read : Files.ToAccess(optArr);
        try
        {
            return new FileStreamSeekableByteChannel(new FileStream(directoryInfo.FullName, mode, access, FileShare.ReadWrite));
        }
        catch (IOException ioe) when (Files.IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe) { HResult = ioe.HResult };
        }
    }

    public virtual DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo directoryInfo, Filter<FileSystemInfo> wrappedFilter)
    {
        var entries = new DirectoryInfo(directoryInfo.ToUri().LocalPath).GetFileSystemInfos("*")
            .Select(e => (FileSystemInfo)e)
            .Where(e => wrappedFilter is null || wrappedFilter.Accept(e))
            .ToList();
        return new DirectoryStream<FileSystemInfo>(entries);
    }

    public virtual FileChannel NewFileChannel(FileSystemInfo directoryInfo, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        return FileChannel.OpenDefault(directoryInfo, options.ToArray());
    }

    public virtual Stream NewInputStream(FileSystemInfo directoryInfo, OpenOption[] options)
    {
        if (options.Length == 0)
            return new FileStream(directoryInfo.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 0);
        return new FileStream(directoryInfo.FullName, Files.ToMode(options), Files.ToAccess(options), FileShare.ReadWrite, 0);
    }

    public virtual Stream NewOutputStream(FileSystemInfo directoryInfo, params OpenOption[] options)
    {
        try
        {
            if (options.Length == 0)
                return File.Open(directoryInfo.FullName, FileMode.Create, FileAccess.Write, FileShare.Read);
            return File.Open(directoryInfo.FullName, Files.ToMode(options), Files.ToAccess(options), FileShare.Read);
        }
        catch (IOException ioe) when (Files.IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe) { HResult = ioe.HResult };
        }
    }

    public virtual V GetFileAttributeView<V>(System.IO.FileSystemInfo path, Type type, params LinkOption[] options)
        where V : FileAttributeView
    {
        throw new NotImplementedException();
    }

    public virtual A ReadAttributes<A>(FileSystemInfo directoryInfo, Type type, LinkOption[] options)
        where A : BasicFileAttributes
    {
        return (A)new BasicFileAttributes(new FileInfo(directoryInfo.FullName));
    }
    public virtual Dictionary<string, object> ReadAttributes(System.IO.FileSystemInfo path, string attributes, params LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual Dictionary<string, object> ReadAttributes(System.IO.FileSystemInfo path, string attribute, object value, params LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileSystemInfo ReadSymbolicLink(FileSystemInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual void SetAttribute(FileSystemInfo directoryInfo, string attribute, object value, LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileSystem GetFileSystem(Uri uri)
    {
        return FileSystems.GetDefault();
    }

}