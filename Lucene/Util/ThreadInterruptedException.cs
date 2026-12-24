namespace Lucene.Util;

/// <summary>
/// Thrown by lucene on detecting that Thread.interrupt() had been called. Unlike Java's
/// InterruptedException, this exception is not checked.
/// </summary>
public sealed class ThreadInterruptedException : Exception
{
    public ThreadInterruptedException(System.Threading.ThreadInterruptedException ie) : base(nameof(System.Threading.ThreadInterruptedException), ie)
    {
    }
}
