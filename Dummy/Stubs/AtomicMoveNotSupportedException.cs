namespace System;
public class AtomicMoveNotSupportedException : Exception
{
    private string dest;
    private string v;

    public AtomicMoveNotSupportedException(string? message, string dest, string v) : base(message)
    {
        this.dest = dest;
        this.v = v;
    }
}