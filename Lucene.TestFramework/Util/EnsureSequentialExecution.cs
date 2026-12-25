namespace Lucene.Tests.Util;

public class EnsureSequentialExecution : IBeforeAllCallback
{
    public virtual void BeforeAll(ExtensionContext context)
    {
        if (context.GetExecutionMode() != ExecutionMode.SameThread)
        {
            throw new InvalidOperationException("Lucene tests must be run sequentially (static globals everywhere).");
        }
    }
}
