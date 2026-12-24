using System.Text;
using J2N;
using J2N.Text;
using Lucene.Util;

namespace Lucene.Tests.Util;

public class StringMockResourceLoader : ResourceLoader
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

    public virtual System.IO.Stream OpenResource(string resource)
    {
        return new System.IO.MemoryStream(text.GetBytes(Encoding.UTF8));
    }
}
