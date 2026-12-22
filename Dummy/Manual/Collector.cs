using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public interface Collector<TIn,TEl,TOut>
{
    void Add(TEl el);
    TOut Done();
}

public class StringCollector: Collector<string, string, string>
{
    StringBuilder result = new StringBuilder();
    private string? separator;
    private string right;
    private bool first = true;

    public StringCollector(string separator, string left = null, string right = null)
    {
        this.separator = separator;
        this.right = right;
        if(left is not null)
        {
            result.Append(left);
        }
            
    }
    public StringCollector()
    {
    }

    public void Add(string el)
    {
        if (first)
        {
            result.Append(el);
            first = false;
        }
        else if(separator is string str)
        {
            result.Append(separator);
            result.Append(el);
        }
        else
        {
            result.Append(el);
        }
    }

    public string Done()
    {
        if (right is not null)
            result.Append(right);
        right = null;
        return result.ToString();
    }

}
internal class ListCollector<T> : Collector<List<T>, T, List<T>>
{
    List<T> result = new List<T>();
    public void Add(T el)
    {
        result.Add(el);
    }

    public List<T> Done()
    {
        return result;
    }
}
internal class HashSetCollector<T> : Collector<HashSet<T>, T, HashSet<T>>
{
    HashSet<T> result = new HashSet<T>();
    public void Add(T el)
    {
        result.Add(el);
    }

    public HashSet<T> Done()
    {
        return result;
    }
}
internal class GroupingCollector<TK, TV> : Collector<Dictionary<TK, IList<TV>>, TV, Dictionary<TK, IList<TV>>>
{
    Dictionary<TK, IList<TV>> result = new Dictionary<TK, IList<TV>>();
    private readonly Func<TV, TK> classifier;

    public GroupingCollector(Func<TV, TK> classifier)
    {
        this.classifier = classifier;
    }

    public void Add(TV el)
    {
        var key = classifier(el);
        if (!result.TryGetValue(key, out var group))
            result.Add(key, group = new List<TV>());
        group.Add(el);
    }

    public Dictionary<TK, IList<TV>> Done()
    {
        return result;
    }
}
internal class DictionaryCollector<TIn, TK, TV> : Collector<Dictionary<TK, TV>, TIn, Dictionary<TK, TV>>
{
    Dictionary<TK, TV> result = new Dictionary<TK, TV>();
    private Func<TIn, TK> fnK;
    private Func<TIn, TV> fnV;
    private Func<TV, TV, TV> merge;

    public DictionaryCollector(Func<TIn, TK> fnK, Func<TIn, TV> fnV)
    {
        this.fnK = fnK;
        this.fnV = fnV;
    }

    public DictionaryCollector(Func<TIn, TK> fnK, Func<TIn, TV> fnV, Func<TV, TV, TV> merge) : this(fnK, fnV)
    {
        this.merge = merge;
    }

    public void Add(TIn el)
    {
        if (merge is not null)
        {
            var key = fnK(el);
            var value = fnV(el);
            result[key] = result.TryGetValue(key, out var existing) ? merge(existing, value) : value;
        }
        else
        {
            result.Add(fnK(el), fnV(el));
        }
    }

    public Dictionary<TK, TV> Done()
    {
        return result;
    }
}