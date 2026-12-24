namespace Lucene.Support;

public class AccessDeniedException : FileSystemException
{
    public AccessDeniedException(string? file, string? other = null, string? reason = null) : base(file, other, reason)
    {
    }

    public AccessDeniedException(string? file, Exception cause) : base(file, null, cause.Message, cause)
    {
    }
}
