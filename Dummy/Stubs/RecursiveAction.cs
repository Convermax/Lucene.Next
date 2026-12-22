namespace System;
public class RecursiveAction
{
    public static int GetSurplusQueuedTaskCount() => 0;

    public static void InvokeAll(Action first, Action second)
    {
        try
        {
            Threading.Tasks.Parallel.Invoke(first, second);
        }
        catch (AggregateException e)
        {
            Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(e.InnerExceptions[0]);
        }
    }
}