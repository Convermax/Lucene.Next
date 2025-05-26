using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Analysis;
public sealed class AnalysisSPILoader<S>
{
    private volatile Dictionary<string, Type> services = Collections.EmptyMap();
    private volatile HashSet<string> originalNames = Collections.EmptySet();
    private readonly Type clazz;
    private static readonly Regex SERVICE_NAME_PATTERN = Pattern.Compile("^[a-zA-Z][a-zA-Z0-9_]+$");
    public AnalysisSPILoader(Type clazz) : this(clazz, null)
    {
    }

    public AnalysisSPILoader(Type clazz, ClassLoader classloader)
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
    /// are visible after the method ends, all iterators (e.g., from {@link #availableServices()},...)
    /// stay consistent.
    /// 
    /// <p><b>NOTE:</b> Only new service providers are added, existing ones are never removed or
    /// replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new service
    /// providers on the given classpath/classloader!</em>
    /// </summary>
    public void Reload(ClassLoader classloader)
    {
        lock (this)
        {
            Objects.RequireNonNull(classloader, "classloader");
            LinkedHashMap<string, Type> services = new LinkedHashMap(this.services);
            LinkedHashSet<string> originalNames = new LinkedHashSet(this.originalNames);
            ServiceLoader.Load(clazz, classloader).Stream().Map(ServiceLoader.Provider.Type()).ForEachOrdered(((service) =>
            {
                string name = null;
                string originalName = null;
                Exception cause = null;
                try
                {
                    originalName = LookupSPIName(service);
                    name = originalName.ToLowerCase(Locale.ROOT);
                    if (!IsValidName(originalName))
                    {
                        throw new ServiceConfigurationError("The name " + originalName + " for " + service.GetName() + " is invalid: Allowed characters are (English) alphabet, digits, and underscore. It should be started with an alphabet.");
                    }
                }
                catch (NoSuchFieldException e)
                {
                    cause = e;
                }
                catch (IllegalAccessException e)
                {
                    cause = e;
                }
                catch (InvalidOperationException e)
                {
                    cause = e;
                }

                if (name == null)
                {
                    throw new ServiceConfigurationError("The class name " + service.GetName() + " has no service name field: [public static final String NAME]", cause);
                }

                // only add the first one for each name, later services will be ignored
                // this allows to place services before others in classpath to make
                // them used instead of others
                //
                // TODO: Should we disallow duplicate names here?
                // Allowing it may get confusing on collisions, as different packages
                // could contain same factory class, which is a naming bug!
                // When changing this be careful to allow reload()!
                if (!services.ContainsKey(name))
                {
                    services.Put(name, service);
                    // preserve (case-sensitive) original name for reference
                    originalNames.Add(originalName);
                }
            }));
            // make sure that the number of lookup keys is same to the number of original names.
            // in fact this constraint should be met in existence checks of the lookup map key,
            // so this is more like an assertion rather than a status check.
            if (services.KeySet().Count != originalNames.Count)
            {
                throw new ServiceConfigurationError("Service lookup key set is inconsistent with original name set!");
            }

            this.services = Map.CopyOf(services);
            this.originalNames = Set.CopyOf(originalNames);
        }
    }

    private bool IsValidName(string name)
    {
        return SERVICE_NAME_PATTERN.Matcher(name).Matches();
    }

    public S NewInstance(string name, Dictionary<string, string> args)
    {
        Type service = LookupClass(name);
        return NewFactoryClassInstance(service, args);
    }

    public Type LookupClass(string name)
    {
        Type service = services[name.ToLowerCase(Locale.ROOT)];
        if (service != null)
        {
            return service;
        }
        else
        {
            throw new ArgumentException("A SPI class of type " + clazz.GetName() + " with name '" + name + "' does not exist. " + "You need to add the corresponding JAR file supporting this SPI to your classpath. " + "The current classpath supports the following names: " + AvailableServices());
        }
    }

    public HashSet<string> AvailableServices()
    {
        return originalNames;
    }

    /// <summary>
    /// Looks up SPI name (static "NAME" field) with appropriate modifiers. Also it must be a String
    /// class and declared in the concrete class.
    /// </summary>
    /// <returns>the SPI name</returns>
    /// <exception cref = "NoSuchFieldException">- if the "NAME" field is not defined.</exception>
    /// <exception cref = "IllegalAccessException">- if the "NAME" field is inaccessible.</exception>
    /// <exception cref = "IllegalStateException">- if the "NAME" field does not have appropriate modifiers or
    ///     isn't a String field.</exception>
    public static string LookupSPIName(Type service)
    {
        Org.Apache.Lucene.Document.Field field = service.GetField("NAME");
        int modifier = field.GetModifiers();
        if (Modifier.IsStatic(modifier) && Modifier.IsFinal(modifier) && Objects.Equals(field.GetDeclaringClass(), service) && Objects.Equals(field.GetType(), typeof(string)))
        {
            return ((string)(field[null ]));
        }

        throw new InvalidOperationException("No SPI name defined.");
    }

    /// <summary>
    /// Creates a new instance of the given {@link AbstractAnalysisFactory} by invoking the
    /// constructor, passing the given argument map.
    /// </summary>
    public static T NewFactoryClassInstance<T>(Type clazz, Dictionary<string, string> args)
        where T : AbstractAnalysisFactory
    {
        try
        {
            return clazz.GetConstructor(typeof(Dictionary)).NewInstance(args);
        }
        catch (InvocationTargetException ite)
        {
            Exception cause = ite.GetCause();
            if (cause is Exception)
            {
                throw (Exception)(cause);
            }

            if (cause is Exception)
            {
                throw (Exception)(cause);
            }

            throw new Exception("Unexpected checked exception while calling constructor of " + clazz.GetName(), cause);
        }
        catch (ReflectiveOperationException e)
        {
            throw new NotSupportedException("Factory " + clazz.GetName() + " cannot be instantiated. This is likely due to missing Map<String,String> constructor.", e);
        }
    }
}