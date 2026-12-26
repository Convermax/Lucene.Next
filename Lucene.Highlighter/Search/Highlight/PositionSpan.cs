namespace Lucene.Search.Highlight;

/// <summary>
/// Utility class to record Positions Spans
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PositionSpan
{
    internal int start;
    internal int end;

    public PositionSpan(int start, int end)
    {
        this.start = start;
        this.end = end;
    }
}
