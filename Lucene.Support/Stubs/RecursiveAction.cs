namespace Lucene.Support;

public class RecursiveAction
{
    public static int GetSurplusQueuedTaskCount() => 0;

    public static void InvokeAll(Action first, Action second)
    {
        try
        {
            System.Threading.Tasks.Parallel.Invoke(first, second);
        }
        catch (AggregateException e)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(e.InnerExceptions[0]);
        }
    }
}
