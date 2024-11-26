
namespace System;
public class ZipInputStream : IDisposable
{
    public ZipInputStream(Stream @in)
    {
    }

    public void CloseEntry()
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public ZipEntry GetNextEntry()
    {
        throw new NotImplementedException();
    }

    public int Read(byte[] buffer)
    {
        throw new NotImplementedException();
    }
}