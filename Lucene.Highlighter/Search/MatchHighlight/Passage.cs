namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A passage is a fragment of source text, scored and possibly with a list of sub-offsets (markers)
/// to be highlighted. The markers can be overlapping or nested, but they're always contained within
/// the passage.
/// </summary>
public class Passage : OffsetRange
{
    public IList<OffsetRange> Markers;

    public Passage(int from, int to, IList<OffsetRange> markers) : base(from, to)
    {
        this.Markers = markers;
    }

    /// <summary>
    /// Passages can't be sliced as it could split previously determined highlight markers.
    /// </summary>
    public override OffsetRange Slice(int from, int to)
    {
        throw new Exception("Passages.slice() does not make sense?");
    }

    public override string ToString()
    {
        return "[" + base.ToString() + ", markers=" + JavaText.Format(Markers) + "]";
    }
}
