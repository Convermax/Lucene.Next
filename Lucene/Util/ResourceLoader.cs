using System.Reflection;

namespace Lucene.Util;

/// <summary>
/// Abstraction for loading resources (streams, files, and classes).
/// </summary>
public interface IResourceLoader
{
    /// <summary>
    /// Opens a named resource
    /// </summary>
    Stream OpenResource(string resource);
    /// <summary>
    /// Finds class of the name and expected type
    /// </summary>
    Type FindClass<T>(string cname, Type expectedType);
    // TODO: fix exception handling
    /// <summary>
    /// Creates an instance of the name and expected type
    /// </summary>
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
