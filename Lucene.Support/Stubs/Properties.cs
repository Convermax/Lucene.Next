using System.Collections;

namespace Lucene.Support;

public class Properties
{
    private IDictionary dictionary;

    public Properties(IDictionary dictionary)
    {
        this.dictionary = dictionary;
    }

    public IEnumerable<string> StringPropertyNames()
    {
        return dictionary.Keys.Cast<string>();
    }

    public string GetProperty(string name)
    {
        return (string)dictionary[name];
    }
}
