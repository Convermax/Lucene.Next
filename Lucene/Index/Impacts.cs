namespace Lucene.Index;

/// <summary>
/// Information about upcoming impacts, ie. (freq, norm) pairs.
/// </summary>
public abstract class Impacts
{
    /// <summary>
    /// Sole constructor. Typically invoked by sub classes.
    /// </summary>
    protected Impacts()
    {
    }

    /// <summary>
    /// Return the number of levels on which we have impacts. The returned value is always greater than
    /// 0 and may not always be the same, even on a single postings list, depending on the current doc
    /// ID.
    /// </summary>
    public abstract int NumLevels { get; }
    /// <summary>
    /// Return the maximum inclusive doc ID until which the list of impacts returned by <see cref="GetImpacts(int)"/> is valid. This is a non-decreasing function of <c>level</c>.
    /// </summary>
    public abstract int GetDocIdUpTo(int level);
    /// <summary>
    /// Return impacts on the given level. These impacts are sorted by increasing frequency and
    /// increasing unsigned norm, and only valid until the doc ID returned by <see cref="GetDocIdUpTo(int)"/> for the same level, included. The returned buffer is never empty. NOTE:
    /// There is no guarantee that these impacts actually appear in postings, only that they trigger
    /// scores that are greater than or equal to the impacts that actually appear in postings.
    /// </summary>
    public abstract FreqAndNormBuffer GetImpacts(int level);
}
