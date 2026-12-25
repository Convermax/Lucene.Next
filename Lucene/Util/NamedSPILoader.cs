using System.Collections;

namespace Lucene.Util;

/// <summary>
/// Helper class for loading named SPIs from classpath (e.g. Codec, PostingsFormat).
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class NamedSPILoader<S> : IEnumerable<S>
    where S : class, NamedSPILoader<S>.INamedSPI
{
    private volatile IDictionary<string, S> services = Collections.EmptyMap<string, S>();
    private readonly Type clazz;
    public NamedSPILoader(Type clazz) : this(clazz, null)
    {
    }

    public NamedSPILoader(Type clazz, ClassLoader classloader)
    {
        this.clazz = clazz;
        // if clazz' classloader is not a parent of the given one, we scan clazz's classloader, too:
        ClassLoader clazzClassloader = clazz.GetClassLoader();
        if (classloader == null)
        {
            classloader = clazzClassloader;
        }

        if (clazzClassloader != null && !IClassLoaderUtils.IsParentClassLoader(clazzClassloader, classloader))
        {
            Reload(clazzClassloader);
        }

        Reload(classloader);
    }

    /// <summary>
    /// <para>
    /// Reloads the internal SPI list from the given <see cref="ClassLoader"/>. Changes to the service list
    /// are visible after the method ends, all iterators (<see cref="GetEnumerator()"/>,...) stay consistent.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new service providers are added, existing ones are never removed or
    /// replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new service
    /// providers on the given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public void Reload(ClassLoader classloader)
    {
        Objects.RequireNonNull(classloader, "classloader");
        LinkedHashMap<string, S> services = new LinkedHashMap<string, S>(this.services);
        foreach (S service in ServiceLoader.Load<S>(clazz, classloader))
        {
            string name = service.GetName();
            // only add the first one for each name, later services will be ignored
            // this allows to place services before others in classpath to make
            // them used instead of others
            if (!services.ContainsKey(name))
            {
                CheckServiceName(name);
                services.Put(name, service);
            }
        }

        this.services = Collections.UnmodifiableMap(services);
    }

    /// <summary>
    /// Validates that a service name meets the requirements of <see cref="INamedSPI"/>
    /// </summary>
    public static void CheckServiceName(string name)
    {
        // based on harmony charset.java
        if (name.Length >= 128)
        {
            throw new ArgumentException("Illegal service name: '" + name + "' is too long (must be < 128 chars).");
        }

        for (int i = 0, len = name.Length; i < len; i++)
        {
            char c = name.CharAt(i);
            if (!IsLetterOrDigit(c))
            {
                throw new ArgumentException("Illegal service name: '" + name + "' must be simple ascii alphanumeric.");
            }
        }
    }

    /// <summary>
    /// Checks whether a character is a letter or digit (ascii) which are defined in the spec.
    /// </summary>
    private static bool IsLetterOrDigit(char c)
    {
        return ('a' <= c && c <= 'z') || ('A' <= c && c <= 'Z') || ('0' <= c && c <= '9');
    }

    public S Lookup(string name)
    {
        if (services.TryGetValue(name, out S? service))
            return service;
        throw new ArgumentException("An SPI class of type " + clazz.GetName() + " with name '" + name + "' does not exist." + "  You need to add the corresponding JAR file supporting this SPI to your classpath." + "  The current classpath supports the following names: [" + string.Join(", ", AvailableServices()) + "]");
    }

    public ISet<string> AvailableServices()
    {
        return services.KeySet();
    }

    public IEnumerator<S> GetEnumerator()
    {
        return services.Values().GetEnumerator();
    }

    /// <summary>
    /// <para>
    /// Interface to support <see cref="Lucene.Util.NamedSPILoader{T}.Lookup(string)"/> by name.
    /// </para>
    /// <para>
    /// Names must be all ascii alphanumeric, and less than 128 characters in length.
    /// </para>
    /// </summary>
    public interface INamedSPI
    {
        string GetName();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
