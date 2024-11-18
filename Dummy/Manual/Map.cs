using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Map
{
    public static Dictionary<TK, TV> CopyOf<TK,TV>(IDictionary<TK, TV> args)
    {
        return args.ToDictionary(kv=>kv.Key,kv=>kv.Value);
    }

    public static Dictionary<TK, TV> Of<TK, TV>()
    {
        throw new NotImplementedException();
    }

    public class Entry
    {
        public static IComparer<KeyValuePair<TK, TV>> ComparingByKey<TK,TV>()
        {
            throw new NotImplementedException();
        }
    }
}
