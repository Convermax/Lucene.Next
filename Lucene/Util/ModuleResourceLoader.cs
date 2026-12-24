using J2N;

namespace Lucene.Util;

public sealed class ModuleResourceLoader : ResourceLoader
{
    private readonly Module module;
    /// <summary>
    /// Creates an instance using the given Java Module to load resources and classes.
    /// </summary>
    public ModuleResourceLoader(Module module)
    {
        this.module = module;
    }

    public System.IO.Stream OpenResource(string resource)
    {
        var stream = module.GetResourceAsStream(resource);
        if (stream == null)
            throw new System.IO.IOException("Resource not found: " + resource);
        return stream;
    }

    public Type FindClass<T>(string cname, Type expectedType)
    {
        try
        {
            var clazz = Class.ForName(module, cname);
            if (clazz == null)
                throw new ClassNotFoundException(cname);
            return clazz.AsSubclass(expectedType);
        }
        catch (Exception e)
        {
            throw new Exception("Cannot load class: " + cname, e);
        }
    }
}
