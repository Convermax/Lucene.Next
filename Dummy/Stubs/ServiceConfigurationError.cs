namespace System;
public class ServiceConfigurationError : Exception
{
    public ServiceConfigurationError(string? message) : base(message)
    {
    }

    public ServiceConfigurationError(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}