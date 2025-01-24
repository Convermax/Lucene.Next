namespace System;
public class AssertionFailedError : Exception
{
    public AssertionFailedError(string? message) : base(message)
    {
    }

    public AssertionFailedError(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}