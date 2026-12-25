using System.Text;
using Lucene.Util;

namespace Lucene.Tests.Util;

public class StringMockResourceLoader : IResourceLoader
{
    internal string text;
    public StringMockResourceLoader(string text)
    {
        this.text = text;
    }

    public virtual Type FindClass<T>(string cname, Type expectedType)
    {
        try
        {
            return Class.ForName(cname).AsSubclass(expectedType);
        }
        catch (Exception e)
        {
            throw new Exception("Cannot load class: " + cname, e);
        }
    }

    public virtual Stream OpenResource(string resource)
    {
        return new MemoryStream(text.GetBytes(Encoding.UTF8));
    }
}
