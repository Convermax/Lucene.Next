using System.Reflection;
using J2N;

namespace Lucene.Util;

public interface ResourceLoader
{
    /// <summary>
    /// Opens a named resource
    /// </summary>
    System.IO.Stream OpenResource(string resource);
    /// <summary>
    /// Finds class of the name and expected type
    /// </summary>
    Type FindClass<T>(string cname, Type expectedType);
    /// <summary>
    /// Creates an instance of the name and expected type
    /// </summary>
     // TODO: fix exception handling
    T NewInstance<T>(string cname, Type expectedType)
    {
        Type clazz = FindClass<T>(cname, expectedType);
        try
        {
            return clazz.GetConstructor().NewInstance<T>();
        }
        catch (Exception e)
        {
            throw new Exception("Cannot create instance: " + cname, e);
        }
    }
}
