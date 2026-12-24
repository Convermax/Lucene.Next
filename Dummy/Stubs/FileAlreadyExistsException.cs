namespace J2N;

public class FileAlreadyExistsException : IOException
{
    public FileAlreadyExistsException(string? message) : base(message)
    {
    }

    public FileAlreadyExistsException(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}
