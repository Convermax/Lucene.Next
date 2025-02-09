

namespace System;
public class BasicFileAttributes
{
    private FileInfo fileInfo;

    public BasicFileAttributes(FileInfo fileInfo)
    {
        this.fileInfo = fileInfo;
    }

    public FileTime CreationTime()
    {
        return new FileTime(fileInfo.CreationTimeUtc);
    }

    public object FileKey()
    {
        throw new NotImplementedException();
    }
}