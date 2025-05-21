using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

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
