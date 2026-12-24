namespace Lucene.Util.Automaton;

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
    public LimitedFiniteStringsIterator(Lucene.Util.Automaton.Automaton a, int limit) : base(a)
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
