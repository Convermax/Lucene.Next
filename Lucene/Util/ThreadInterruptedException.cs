namespace Lucene.Util;
public sealed class ThreadInterruptedException : Exception
{
    public ThreadInterruptedException(System.Threading.ThreadInterruptedException ie) : base(nameof(System.Threading.ThreadInterruptedException), ie)
    {
    }
}