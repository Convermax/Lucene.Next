using J2N;

namespace Lucene.Internal.Hppc;

public class BufferAllocationException : Exception
{
    public BufferAllocationException(string message) : base(message)
    {
    }

    public BufferAllocationException(string message, params object[] args) : this(message, null, args)
    {
    }

    public BufferAllocationException(string message, Exception t, params object[] args) : base(FormatMessage(message, t, args), t)
    {
    }

    private static string FormatMessage(string message, Exception t, params object[] args)
    {
        try
        {
            return String.Format(Locale.ROOT, message, args);
        }
        catch (FormatException e)
        {
            BufferAllocationException substitute = new BufferAllocationException(message + " [ILLEGAL FORMAT, ARGS SUPPRESSED]");
            if (t != null)
            {
                substitute.AddSuppressed(t);
            }

            substitute.AddSuppressed(e);
            throw substitute;
        }
    }
}
