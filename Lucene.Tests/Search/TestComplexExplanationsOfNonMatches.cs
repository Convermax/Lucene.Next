using Lucene.Tests.Search;

namespace Lucene.Search;

public class TestComplexExplanationsOfNonMatches : TestComplexExplanations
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
