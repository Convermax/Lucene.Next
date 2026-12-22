using J2N.IO;
using J2N.Threading.Atomic;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class Collectors
{
    public static Collector<Dictionary<Type, IList<T>>, T, Dictionary<Type, IList<T>>> GroupingBy<T>(Func<T, object> value)
    {
        return new GroupingCollector<Type, T>(el => (Type)value(el));
    }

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
        return new StringCollector(middle, left, right);
    }

    public static Collector<List<T>, T, List<T>> ToList<T>()
    {
        return new ListCollector<T>();
    }

    public static Collector<Dictionary<TK, TV>, TIn, Dictionary<TK,TV>> ToMap<TIn, TK,TV>(Func<TIn,TK> fnK, Func<TIn, TV> fnV)
    {
        return new DictionaryCollector<TIn, TK, TV>(fnK, fnV);
    }

    public static Collector<Dictionary<TK, TV>, TIn, Dictionary<TK, TV>> ToMap<TIn, TK, TV>(Func<TIn, TK> fnK, Func<TIn, TV> fnV, Func<TV, TV, TV> merge)
    {
        return new DictionaryCollector<TIn, TK, TV>(fnK, fnV, merge);
    }
    public static Collector<HashSet<T>, T, HashSet<T>> ToSet<T>()
    {
        return new HashSetCollector<T>();
    }
}
