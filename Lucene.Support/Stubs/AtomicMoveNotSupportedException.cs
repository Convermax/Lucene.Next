namespace Lucene.Support;

public class AtomicMoveNotSupportedException : FileSystemException
{
    public AtomicMoveNotSupportedException(string? source, string? target, string? reason) : base(source, target, reason)
    {
    }
}
