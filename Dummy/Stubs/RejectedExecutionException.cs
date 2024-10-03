namespace System;
public class RejectedExecutionException : Exception
{
    public RejectedExecutionException(string? message) : base(message)
    {
    }
}