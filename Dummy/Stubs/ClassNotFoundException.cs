namespace System;
public class ClassNotFoundException : Exception
{
    public ClassNotFoundException(string? message) : base(message)
    {
    }
}