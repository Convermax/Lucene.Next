using Lucene.Search;

namespace Lucene.Tests.Util;

internal sealed class TestRuleSetupAndRestoreInstanceEnv : IBeforeAfterCallback
{
    private int savedBoolMaxClauseCount;
    public void Before()
    {
        savedBoolMaxClauseCount = IndexSearcher.GetMaxClauseCount();
    }

    public void After()
    {
        IndexSearcher.SetMaxClauseCount(savedBoolMaxClauseCount);
    }
}
