namespace System;
public class FileSystemException : Exception
{
    private string v;

    public FileSystemException(string? message, Exception? innerException, string v) : base(message, innerException)
    {
        this.v = v;
    }
}