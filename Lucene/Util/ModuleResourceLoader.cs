namespace Lucene.Util;

/// <summary>
/// <para>
/// Simple <see cref="IResourceLoader"/> that uses <c>Module.GetResourceAsStream(string)</c> and <c>Class.ForName(Module, string)</c> to open resources and classes, respectively. Resource paths must be
/// absolute to module's root.
/// </para>
/// <para>
/// To use this class, you must open the module to the <c>org.apache.lucene.core</c> module,
/// otherwise resources can't be looked up.
/// </para>
/// </summary>
public sealed class ModuleResourceLoader : IResourceLoader
{
    private readonly Module module;
    /// <summary>
    /// Creates an instance using the given Java Module to load resources and classes.
    /// </summary>
    public ModuleResourceLoader(Module module)
    {
        this.module = module;
    }

    public Stream OpenResource(string resource)
    {
        var stream = module.GetResourceAsStream(resource);
        if (stream == null)
            throw new IOException("Resource not found: " + resource);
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
