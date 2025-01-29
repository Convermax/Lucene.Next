using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util;
public sealed class NamedSPILoader<S> : IEnumerable<S>
    where S: class, NamedSPILoader<S>.NamedSPI
{
    private volatile Dictionary<string, S> services = Collections.EmptyMap<string, S>();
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

        if (clazzClassloader != null && !ClassLoaderUtils.IsParentClassLoader(clazzClassloader, classloader))
        {
            Reload(clazzClassloader);
        }

        Reload(classloader);
    }

    /// <summary>
    /// Reloads the internal SPI list from the given {@link ClassLoader}. Changes to the service list
    /// are visible after the method ends, all iterators ({@link #iterator()},...) stay consistent.
    /// 
    /// <p><b>NOTE:</b> Only new service providers are added, existing ones are never removed or
    /// replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new service
    /// providers on the given classpath/classloader!</em>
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
    /// Validates that a service name meets the requirements of {@link NamedSPI}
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
        S? service = services.GetValueOrDefault(name);
        if (service != null)
            return service;
        throw new ArgumentException("An SPI class of type " + clazz.GetName() + " with name '" + name + "' does not exist." + "  You need to add the corresponding JAR file supporting this SPI to your classpath." + "  The current classpath supports the following names: " + AvailableServices());
    }

    public HashSet<string> AvailableServices()
    {
        return services.KeySet();
    }

    public IEnumerator<S> GetEnumerator()
    {
        return services.Values().GetEnumerator();
    }

    /// <summary>
    /// Interface to support {@link NamedSPILoader#lookup(String)} by name.
    /// 
    /// <p>Names must be all ascii alphanumeric, and less than 128 characters in length.
    /// </summary>
    public interface NamedSPI
    {
        string GetName();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}