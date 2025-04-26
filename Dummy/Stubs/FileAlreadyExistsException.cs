
namespace System;
public class FileAlreadyExistsException : IOException
{
    public FileAlreadyExistsException(string? message) : base(message)
    {
    }

    public FileAlreadyExistsException(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}