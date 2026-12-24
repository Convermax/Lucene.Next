using J2N;
using Lucene.Index;

namespace Lucene.Tests.Index;

public abstract class SuppressingConcurrentMergeScheduler : ConcurrentMergeScheduler
{
    protected override void HandleMergeException(Exception exc)
    {
        // Suppress if any exception in the cause chain is OK. Rethrow the original otherwise.
        Exception cause = exc;
        while (cause != null)
        {
            if (IsOK(cause))
            {
                return;
            }

            cause = cause.GetCause();
        }

        base.HandleMergeException(exc);
    }

    protected abstract bool IsOK(Exception t);
}
