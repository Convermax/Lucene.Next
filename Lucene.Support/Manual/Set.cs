using System.Collections.Frozen;

namespace Lucene.Support;

public class Set
{
    public static ISet<TK> CopyOf<TK>(IEnumerable<TK> args)
    {
        return args.AsEnumerable().ToHashSet().ToFrozenSet();
    }

    public static HashSet<T> Of<T>(params T[] val)
    {
        return val.ToHashSet();
    }
}
