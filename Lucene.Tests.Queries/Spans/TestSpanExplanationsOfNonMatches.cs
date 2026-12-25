using Lucene.Search;
using Lucene.Tests.Search;

namespace Lucene.Queries.Spans;

public class TestSpanExplanationsOfNonMatches : TestSpanExplanations
{
    /// <summary>
    /// Overrides superclass to ignore matches and focus on non-matches
    /// </summary>
    /// <remarks>@seeCheckHits#checkNoMatchExplanations</remarks>
    public override void Qtest(Query q, int[] expDocNrs)
    {
        CheckHits.CheckNoMatchExplanations(q, FieldName, searcher, expDocNrs);
    }
}
