using J2N.IO;
using J2N.Threading.Atomic;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Collectors
{
    public static Collector<string, string,string> Joining(string vals)
    {
        return new StringCollector(vals);
    }
    public static Collector<string, string, string> Joining()
    {
        return new StringCollector();
    }

    public static Collector<string, string, string> Joining(string middle, string left, string right)
    {
        throw new NotImplementedException();
    }

    public static Collector<List<T>, T, List<T>> ToList<T>()
    {
        return new ListCollector<T>();
    }

    public static Collector<Dictionary<TK, TV>, TIn, Dictionary<TK,TV>> ToMap<TIn, TK,TV>(Func<TIn,TK> value1, Func<TIn, TV> value2)
    {
        throw new NotImplementedException();
    }

    public static Collector<HashSet<T>, T, HashSet<T>> ToSet<T>()
    {
        throw new NotImplementedException();
    }
}
