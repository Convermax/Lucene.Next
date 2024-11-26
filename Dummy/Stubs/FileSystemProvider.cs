

namespace System;
public class FileSystemProvider
{
    public virtual void CheckAccess(DirectoryInfo directoryInfo, AccessMode[] modes)
    {
        throw new NotImplementedException();
    }

    public virtual void Copy(DirectoryInfo directoryInfo1, DirectoryInfo directoryInfo2, CopyOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual void CreateDirectory(DirectoryInfo directoryInfo, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual void CreateLink(DirectoryInfo directoryInfo1, DirectoryInfo directoryInfo2)
    {
        throw new NotImplementedException();
    }

    public virtual void CreateSymbolicLink(DirectoryInfo directoryInfo1, DirectoryInfo directoryInfo2, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual void Delete(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual bool DeleteIfExists(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual FileAttributeView GetFileAttributeView(DirectoryInfo directoryInfo, Type type, LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual FileStore GetFileStore(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual DirectoryInfo GetPath(Uri uri)
    {
        throw new NotImplementedException();
    }

    public virtual bool IsHidden(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual bool IsSameFile(DirectoryInfo directoryInfo1, DirectoryInfo directoryInfo2)
    {
        throw new NotImplementedException();
    }

    public virtual void Move(DirectoryInfo directoryInfo1, DirectoryInfo directoryInfo2, CopyOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual AsynchronousFileChannel NewAsynchronousFileChannel(DirectoryInfo directoryInfo, HashSet<OpenOption> options, ExecutorService executor, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual SeekableByteChannel NewByteChannel(DirectoryInfo directoryInfo, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual DirectoryStream<DirectoryInfo> NewDirectoryStream(DirectoryInfo directoryInfo, Filter<DirectoryInfo> wrappedFilter)
    {
        throw new NotImplementedException();
    }

    public virtual FileChannel NewFileChannel(DirectoryInfo directoryInfo, HashSet<OpenOption> options, FileAttribute<object>[] attrs)
    {
        throw new NotImplementedException();
    }

    public virtual Stream NewInputStream(DirectoryInfo directoryInfo, OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual Stream NewOutputStream(DirectoryInfo directoryInfo, OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual V GetFileAttributeView<V>(System.IO.DirectoryInfo path, Type type, params LinkOption[] options)
        where V : FileAttributeView
    {
        throw new NotImplementedException();
    }

    public virtual A ReadAttributes<A>(DirectoryInfo directoryInfo, Type type, LinkOption[] options)
        where A : BasicFileAttributes
    {
        throw new NotImplementedException();
    }
    public virtual Dictionary<string, object> ReadAttributes(System.IO.DirectoryInfo path, string attributes, params LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual Dictionary<string, object> ReadAttributes(System.IO.DirectoryInfo path, string attribute, object value, params LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public virtual DirectoryInfo ReadSymbolicLink(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public virtual void SetAttribute(DirectoryInfo directoryInfo, string attribute, object value, LinkOption[] options)
    {
        throw new NotImplementedException();
    }

    public FileSystem GetFileSystem(Uri uri)
    {
        throw new NotImplementedException();
    }

    public class MaxOpenHandles
    {
        public static int MAX_OPEN_FILES { get; set; }

        public int Limit()
        {
            throw new NotImplementedException();
        }
    }
}