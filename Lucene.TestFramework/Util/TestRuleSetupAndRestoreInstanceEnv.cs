using Lucene.Search;

namespace Lucene.Tests.Util;

internal sealed class TestRuleSetupAndRestoreInstanceEnv : IBeforeAfterCallback
{
    private int savedBoolMaxClauseCount;
    public void Before()
    {
        savedBoolMaxClauseCount = IndexSearcher.MaxClauseCount;
    }

    public void After()
    {
        IndexSearcher.MaxClauseCount = savedBoolMaxClauseCount;
    }
}
