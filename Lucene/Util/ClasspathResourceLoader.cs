using System.Reflection;

namespace Lucene.Util;

/// <summary>
/// Simple <see cref="IResourceLoader"/> that uses <see cref="TypeUtils.GetResourceAsStream(Assembly, string)"/> and
/// <see cref="Class.ForName(string, bool, Assembly)"/> to open resources and classes, respectively.
/// </summary>
public sealed class ClasspathResourceLoader : IResourceLoader
{
    private readonly Type clazz;
    private readonly Assembly loader;
    /// <summary>
    /// Creates an instance using the given assembly to load resources and classes. Resource paths
    /// must be absolute.
    /// </summary>
    public ClasspathResourceLoader(Assembly loader) : this(null, loader)
    {
    }

    /// <summary>
    /// Creates an instance using the class's assembly to load resources and classes. Resources are
    /// resolved relative to the given class, if path is not absolute.
    /// </summary>
    public ClasspathResourceLoader(Type clazz) : this(clazz, clazz.Assembly)
    {
    }

    private ClasspathResourceLoader(Type clazz, Assembly loader)
    {
        this.clazz = clazz;
        this.loader = loader;
    }

    public Stream OpenResource(string resource)
    {
        Stream stream = (clazz != null) ? clazz.GetResourceAsStream(resource) : loader.GetResourceAsStream(resource);
        if (stream == null)
        {
            throw new IOException("Resource not found: " + resource);
        }

        return stream;
    }

    public Type FindClass<T>(string cname, Type expectedType)
    {
        try
        {
            return Class.ForName(cname, true, loader).AsSubclass(expectedType);
        }
        catch (Exception e)
        {
            throw new Exception("Cannot load class: " + cname, e);
        }
    }
}
