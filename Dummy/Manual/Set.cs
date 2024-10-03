using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Set
{
    public static HashSet<TK> CopyOf<TK>(HashSet<TK> args)
    {
        return args.AsEnumerable().ToHashSet();
    }

    public static HashSet<T> Of<T>(params T[] v1)
    {
        throw new NotImplementedException();
    }
}
