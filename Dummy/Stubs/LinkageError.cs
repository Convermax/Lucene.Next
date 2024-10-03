namespace System;
public class LinkageError : Exception
{
    public LinkageError(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}