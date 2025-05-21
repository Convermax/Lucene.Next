

using System.IO;

namespace System;
public class FileSystemProvider
{
    public virtual void CheckAccess(FileSystemInfo directoryInfo, AccessMode[] modes)
    {
        throw new NotImplementedException();
    }

    public virtual void Copy(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2, CopyOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual void CreateDirectory(FileSystemInfo directoryInfo, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual void CreateLink(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2)
    {
        throw new NotImplementedException();
    }

    public virtual void CreateSymbolicLink(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual void Delete(FileSystemInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual bool DeleteIfExists(FileSystemInfo directoryInfo)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public virtual bool IsSameFile(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2)
    {
        throw new NotImplementedException();
    }

    public virtual void Move(FileSystemInfo directoryInfo1, FileSystemInfo directoryInfo2, CopyOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual AsynchronousFileChannel NewAsynchronousFileChannel(FileSystemInfo directoryInfo, HashSet<OpenOption> options, ExecutorService executor, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual SeekableByteChannel NewByteChannel(FileSystemInfo directoryInfo, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo directoryInfo, Filter<FileSystemInfo> wrappedFilter)
    {
        throw new NotImplementedException();
    }

    public virtual FileChannel NewFileChannel(FileSystemInfo directoryInfo, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual Stream NewInputStream(FileSystemInfo directoryInfo, OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual Stream NewOutputStream(FileSystemInfo directoryInfo, params OpenOption[] options)
    {
        if (options.Length > 0)
            throw new NotImplementedException();
        return File.Open(directoryInfo.ToAbsolutePath().ToString(), FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    public virtual V GetFileAttributeView<V>(System.IO.FileSystemInfo path, Type type, params LinkOption[] options)
        where V : FileAttributeView
    {
        throw new NotImplementedException();
    }

    public virtual A ReadAttributes<A>(FileSystemInfo directoryInfo, Type type, LinkOption[] options)
        where A : BasicFileAttributes
    {
        throw new NotImplementedException();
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