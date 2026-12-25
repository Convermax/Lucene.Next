using System.Text;

namespace Lucene.Support;

public interface ICollector<TIn, TEl, TOut>
{
    void Add(TEl el);
    TOut Done();
}

public class StringCollector : ICollector<string, string, string>
{
    StringBuilder result = new StringBuilder();
    private readonly bool validate;
    private readonly string? separator;
    private readonly string? left;
    private string? right;
    private bool first = true;

    public StringCollector(string separator, string? left = null, string? right = null)
    {
        this.validate = true;
        this.separator = separator;
        this.left = left;
        this.right = right;
    }

    public StringCollector()
    {
    }

    private void Validate()
    {
        if (validate && (separator is null || left is null || right is null))
            throw new ArgumentNullException(separator is null ? nameof(separator) : left is null ? nameof(left) : nameof(right));
    }

    public void Add(string el)
    {
        Validate();
        string s = el ?? "null";
        if (first)
        {
            if (left is not null)
                result.Append(left);
            result.Append(s);
            first = false;
        }
        else if (separator is string str)
        {
            result.Append(str);
            result.Append(s);
        }
        else
        {
            result.Append(s);
        }
    }

    public string Done()
    {
        Validate();
        if (first && left is not null)
            result.Append(left);
        if (right is not null)
            result.Append(right);
        right = null;
        return result.ToString();
    }
}

internal class ListCollector<T> : ICollector<List<T>, T, List<T>>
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

internal class HashSetCollector<T> : ICollector<HashSet<T>, T, HashSet<T>>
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

internal class GroupingCollector<TK, TV> : ICollector<Dictionary<TK, IList<TV>>, TV, Dictionary<TK, IList<TV>>>
{
    Dictionary<TK, IList<TV>> result = new Dictionary<TK, IList<TV>>();
    private readonly Func<TV, TK> classifier;

    public GroupingCollector(Func<TV, TK> classifier)
    {
        this.classifier = classifier;
    }

    public void Add(TV el)
    {
        ArgumentNullException.ThrowIfNull(classifier);
        var key = classifier(el);
        ArgumentNullException.ThrowIfNull(key);
        if (!result.TryGetValue(key, out var group))
            result.Add(key, group = new List<TV>());
        group.Add(el);
    }

    public Dictionary<TK, IList<TV>> Done()
    {
        return result;
    }
}

internal class DictionaryCollector<TIn, TK, TV> : ICollector<Dictionary<TK, TV>, TIn, Dictionary<TK, TV>>
{
    Dictionary<TK, TV> result = new Dictionary<TK, TV>();
    private readonly Func<TIn, TK> fnK;
    private readonly Func<TIn, TV> fnV;
    private readonly Func<TV, TV, TV>? merge;
    private readonly bool hasMerge;

    public DictionaryCollector(Func<TIn, TK> fnK, Func<TIn, TV> fnV)
    {
        this.fnK = fnK;
        this.fnV = fnV;
    }

    public DictionaryCollector(Func<TIn, TK> fnK, Func<TIn, TV> fnV, Func<TV, TV, TV> merge) : this(fnK, fnV)
    {
        this.merge = merge;
        this.hasMerge = true;
    }

    public void Add(TIn el)
    {
        ArgumentNullException.ThrowIfNull(fnK);
        ArgumentNullException.ThrowIfNull(fnV);
        if (hasMerge)
            ArgumentNullException.ThrowIfNull(merge);
        var key = fnK(el);
        var value = fnV(el);
        if (value is null)
            throw new ArgumentNullException(nameof(el), "Null value in Collectors.ToMap");
        if (hasMerge)
        {
            if (result.TryGetValue(key, out var existing))
            {
                var merged = merge!(existing, value);
                if (merged is null)
                    result.Remove(key);
                else
                    result[key] = merged;
            }
            else
            {
                result[key] = value;
            }
        }
        else
        {
            if (result.ContainsKey(key))
                throw new InvalidOperationException($"Duplicate key {key}");
            result[key] = value;
        }
    }

    public Dictionary<TK, TV> Done()
    {
        return result;
    }
}
