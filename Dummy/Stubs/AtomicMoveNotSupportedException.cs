namespace J2N;

public class AtomicMoveNotSupportedException : FileSystemException
{
    public AtomicMoveNotSupportedException(string? source, string? target, string? reason) : base(source, target, reason)
    {
    }
}
