using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public interface Collector<TIn,TEl,TOut>
{
    void Add(TEl el);
    TOut Done();
}

public class StringCollector: Collector<string, string, string>
{
    StringBuilder result = new StringBuilder();
    private string? separator;
    private bool first = true;

    public StringCollector(string separator)
    {
        this.separator = separator;
    }
    public StringCollector()
    {
    }

    public void Add(string el)
    {
        if (first)
        {
            result.Append(el);
        }
        else if(separator is string str)
        {
            result.Append(separator);
            result.Append(str);
        }
    }

    public string Done()
    {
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