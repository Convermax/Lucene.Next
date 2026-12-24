namespace Lucene.Support;

public class ServiceConfigurationError : Exception
{
    public ServiceConfigurationError(string? message) : base(message)
    {
    }

    public ServiceConfigurationError(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}
