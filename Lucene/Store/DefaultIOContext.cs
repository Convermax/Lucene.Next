using J2N;
using static Lucene.Store.IOContext;

namespace Lucene.Store;

record DefaultIOContext : Lucene.Store.IOContext
{
    private readonly ISet<object> hints;

    public DefaultIOContext(HashSet<object> hints)
    {
        this.hints = CheckOneHintPerType(hints);
    }

    /// <summary>
    /// Returns an immutable copy of {@code hints}, rejecting any type given more than once.
    /// </summary>
    internal static ISet<object> CheckOneHintPerType(ISet<object> hints)
    {
        ISet<object> copy = Set.CopyOf(Objects.RequireNonNull(hints));
        Dictionary<Type, IList<object>> hintClasses = copy.Stream().Collect(Collectors.GroupingBy<object>(v => v.GetType()));
        foreach (var hintType in hintClasses.EntrySet())
        {
            if (hintType.GetValue().Count > 1)
            {
                throw new ArgumentException("Multiple hints of type " + hintType + " specified");
            }
        }

        return copy;
    }

    public DefaultIOContext(params object[] hints) : this(new HashSet<object>(hints))
    {
    }

    public virtual Context DoContext()
    {
        return Context.DEFAULT;
    }

    public virtual MergeInfo MergeInfo()
    {
        return null;
    }

    public virtual FlushInfo FlushInfo()
    {
        return null;
    }

    public virtual Lucene.Store.IOContext WithHints(params object[] hints)
    {
        return new DefaultIOContext(hints);
    }

    public ISet<object> Hints()
    {
        return hints;
    }

    public virtual bool Equals(DefaultIOContext? other)
    {
        return other is not null && hints.SetEquals(other.hints);
    }

    public override int GetHashCode()
    {
        return hints.Aggregate(0, (hash, hint) => unchecked(hash + hint.GetHashCode()));
    }
}
