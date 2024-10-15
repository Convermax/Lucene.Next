namespace System;
public class AssertionFailedError : Exception
{
    public AssertionFailedError(string? message) : base(message)
    {
    }
}