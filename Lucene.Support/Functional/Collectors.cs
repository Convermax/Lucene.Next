namespace Lucene.Support;

public class Collectors
{
    public static ICollector<Dictionary<Type, IList<T>>, T, Dictionary<Type, IList<T>>> GroupingBy<T>(Func<T, object> value)
    {
        return new GroupingCollector<Type, T>(el => (Type)value(el));
    }

    public static ICollector<string, string, string> Joining(string vals)
    {
        return new StringCollector(vals, string.Empty, string.Empty);
    }

    public static ICollector<string, string, string> Joining()
    {
        return new StringCollector();
    }

    public static ICollector<string, string, string> Joining(string middle, string left, string right)
    {
        return new StringCollector(middle, left, right);
    }

    public static ICollector<List<T>, T, List<T>> ToList<T>()
    {
        return new ListCollector<T>();
    }

    public static ICollector<Dictionary<TK, TV>, TIn, Dictionary<TK, TV>> ToMap<TIn, TK, TV>(Func<TIn, TK> fnK, Func<TIn, TV> fnV)
    {
        return new DictionaryCollector<TIn, TK, TV>(fnK, fnV);
    }

    public static ICollector<Dictionary<TK, TV>, TIn, Dictionary<TK, TV>> ToMap<TIn, TK, TV>(Func<TIn, TK> fnK, Func<TIn, TV> fnV, Func<TV, TV, TV> merge)
    {
        return new DictionaryCollector<TIn, TK, TV>(fnK, fnV, merge);
    }

    public static ICollector<HashSet<T>, T, HashSet<T>> ToSet<T>()
    {
        return new HashSetCollector<T>();
    }
}
