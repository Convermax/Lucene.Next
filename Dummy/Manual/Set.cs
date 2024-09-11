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
}
