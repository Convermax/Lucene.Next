namespace System;
public class FileAlreadyExistsException : Exception
{
    public FileAlreadyExistsException(string? message) : base(message)
    {
    }
}