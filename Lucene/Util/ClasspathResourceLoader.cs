using J2N;

namespace Lucene.Util;

public sealed class ClasspathResourceLoader : ResourceLoader
{
    private readonly Type clazz;
    private readonly ClassLoader loader;
    /// <summary>
    /// Creates an instance using the given classloader to load Resources and classes. Resource paths
    /// must be absolute.
    /// </summary>
    public ClasspathResourceLoader(ClassLoader loader) : this(null, loader)
    {
    }

    /// <summary>
    /// Creates an instance using the context classloader to load Resources and classes Resources are
    /// resolved relative to the given class, if path is not absolute.
    /// </summary>
    public ClasspathResourceLoader(Type clazz) : this(clazz, clazz.GetClassLoader())
    {
    }

    private ClasspathResourceLoader(Type clazz, ClassLoader loader)
    {
        this.clazz = clazz;
        this.loader = loader;
    }

    public System.IO.Stream OpenResource(string resource)
    {
        Stream stream = (clazz != null) ? clazz.GetResourceAsStream(resource) : loader.GetResourceAsStream(resource);
        if (stream == null)
        {
            throw new System.IO.IOException("Resource not found (if you use Java Module System, make sure to open " + "module and package containing resources to 'lucene.core' module): " + resource);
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
