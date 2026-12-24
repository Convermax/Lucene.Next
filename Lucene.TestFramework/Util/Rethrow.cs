namespace Lucene.Tests.Util;

public sealed class Rethrow
{
    private Rethrow()
    {
    }

    /// <summary>
    /// Rethrows <code>t</code> (identical object).
    /// </summary>
    public static void DoRethrow(Exception t)
    {
        Util.Rethrow.Rethrow0<Exception>(t);
    }

    private static void Rethrow0<T>(Exception t)
        where T : Exception
    {
        throw new Exception("remove later", (T)(t));
        throw (T)(t);
    }
}
