namespace Lucene.Util.Automaton;

/// <summary>
/// <para>
/// <see cref="FiniteStringsIterator"/> which limits the number of iterated accepted strings. If more than
/// <c>limit</c> strings are accepted, the first <c>limit</c> strings found are returned.
/// </para>
/// <para>
/// If the <see cref="Automaton"/> has cycles then this iterator may throw an <c>IllegalArgumentException</c>, but this is not guaranteed!
/// </para>
/// <para>
/// Be aware that the iteration order is implementation dependent and may change across releases.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LimitedFiniteStringsIterator : FiniteStringsIterator
{
    /// <summary>
    /// Maximum number of finite strings to create.
    /// </summary>
    private readonly int limit;
    /// <summary>
    /// Number of generated finite strings.
    /// </summary>
    private int count = 0;
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "a">Automaton to create finite string from.</param>
    /// <param name = "limit">Maximum number of finite strings to create, or -1 for infinite.</param>
    public LimitedFiniteStringsIterator(Automaton a, int limit) : base(a)
    {
        if (limit != -1 && limit <= 0)
        {
            throw new ArgumentException("limit must be -1 (which means no limit), or > 0; got: " + limit);
        }

        this.limit = limit > 0 ? limit : int.MaxValue;
    }

    public override IntsRef Next()
    {
        if (count >= limit)
        {
            // Abort on limit.
            return null;
        }

        IntsRef result = base.Next();
        if (result != null)
        {
            count++;
        }

        return result;
    }

    /// <summary>
    /// Number of iterated finite strings.
    /// </summary>
    public virtual int Size()
    {
        return count;
    }
}
