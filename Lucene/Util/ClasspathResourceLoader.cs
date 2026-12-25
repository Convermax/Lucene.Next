namespace Lucene.Util;

/// <summary>
/// <para>
/// Simple <see cref="IResourceLoader"/> that uses <c>ClassLoader.GetResourceAsStream(string)</c> and
/// <c>Class.ForName(string, bool, ClassLoader)</c> to open resources and classes, respectively.
/// </para>
/// <para>
/// To use this class with the Java Module System, you must open all modules on classpath that
/// contain resources to the <c>org.apache.lucene.core</c> module, otherwise resources can't be
/// looked up. It is recommended to use <see cref="ModuleResourceLoader"/> for such use cases as this would
/// limit to certain modules.
/// </para>
/// </summary>
/// <seealso cref="ModuleResourceLoader"/>
public sealed class ClasspathResourceLoader : IResourceLoader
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

    public Stream OpenResource(string resource)
    {
        Stream stream = (clazz != null) ? clazz.GetResourceAsStream(resource) : loader.GetResourceAsStream(resource);
        if (stream == null)
        {
            throw new IOException("Resource not found (if you use Java Module System, make sure to open " + "module and package containing resources to 'lucene.core' module): " + resource);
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
