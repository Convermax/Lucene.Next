using J2N;

namespace Lucene.Tests.Util;

public class EnsureSequentialExecution : BeforeAllCallback
{
    public virtual void BeforeAll(ExtensionContext context)
    {
        if (context.GetExecutionMode() != ExecutionMode.SAME_THREAD)
        {
            throw new InvalidOperationException("Lucene tests must be run sequentially (static globals everywhere).");
        }
    }
}
