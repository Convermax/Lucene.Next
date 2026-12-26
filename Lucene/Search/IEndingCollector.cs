namespace Lucene.Search;

/// <summary>
/// A leaf collector that can be asked whether it wants more documents of its segment. In Java it throws a <see cref="CollectionTerminatedException"/>,
/// which costs next to nothing there. In .NET that takes about two microseconds, as long as a small search. So it does here only when nobody asks, as when
/// another collector stands between it and the scorer.
/// </summary>
internal interface IEndingCollector
{
    /// <summary>
    /// Whether the caller looks at <see cref="HasEnded"/> after each call that hands over documents, and stops if it is true. Then nothing is thrown.
    /// </summary>
    bool CallerAsks { set; }

    /// <summary>
    /// Whether no document that comes later in the segment can change the result.
    /// </summary>
    bool HasEnded { get; }

    /// <summary>
    /// Whether it can end before the segment does.
    /// </summary>
    bool MayEnd { get; }

    /// <summary>
    /// The collector, if it may end, and from now on it is asked. Otherwise null.
    /// </summary>
    static IEndingCollector Ask(ILeafCollector collector)
    {
        if (collector is IEndingCollector { MayEnd: true } ending)
        {
            ending.CallerAsks = true;
            return ending;
        }

        return null;
    }
}
