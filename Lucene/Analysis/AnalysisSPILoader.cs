using System.Reflection;
using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// Helper class for loading named SPIs from classpath (e.g. Tokenizers, TokenStreams).
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class AnalysisSPILoader<S>
{
    private volatile IDictionary<string, Type> services = Collections.EmptyMap<string, Type>();
    private volatile ISet<string> originalNames = Collections.EmptySet<string>();
    private readonly Type clazz;
    private static readonly Regex SERVICE_NAME_PATTERN = new Regex("^[a-zA-Z][a-zA-Z0-9_]+$", RegexOptions.Compiled);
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

        if (clazzClassloader != null && !IClassLoaderUtils.IsParentClassLoader(clazzClassloader, classloader))
        {
            Reload(clazzClassloader);
        }

        Reload(classloader);
    }

    /// <summary>
    /// <para>
    /// Reloads the internal SPI list from the given <see cref="ClassLoader"/>. Changes to the service list
    /// are visible after the method ends, all iterators (e.g., from <see cref="AvailableServices()"/>,...)
    /// stay consistent.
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
        lock (this)
        {
            Objects.RequireNonNull(classloader, "classloader");
            LinkedHashMap<string, Type> services = new LinkedHashMap<string, Type>(this.services);
            LinkedHashSet<string> originalNames = new LinkedHashSet<string>(this.originalNames);
            ServiceLoader.Load(clazz, classloader).Stream().ForEachOrdered((Action<Type>)((service) =>
            {
                string name = null;
                string originalName = null;
                Exception cause = null;
                try
                {
                    originalName = AnalysisSPILoader<S>.LookupSPIName(service);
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
        return NewFactoryClassInstance<S>(service, args);
    }

    public Type LookupClass(string name)
    {
        Type? service = services.GetValueOrDefaultNullable(name.ToLowerCase(Locale.ROOT));
        if (service != null)
        {
            return service;
        }
        else
        {
            throw new ArgumentException("A SPI class of type " + clazz.GetName() + " with name '" + name + "' does not exist. " + "You need to add the corresponding JAR file supporting this SPI to your classpath. " + "The current classpath supports the following names: [" + string.Join(", ", AvailableServices()) + "]");
        }
    }

    public ISet<string> AvailableServices()
    {
        return originalNames;
    }

    /// <summary>
    /// Looks up SPI name (static "NAME" field) with appropriate modifiers. Also it must be a String
    /// class and declared in the concrete class.
    /// </summary>
    /// <returns>the SPI name</returns>
    /// <exception cref="NoSuchFieldException">- if the "NAME" field is not defined.</exception>
    /// <exception cref="InvalidOperationException">- if the "NAME" field does not have appropriate modifiers or
    ///     isn't a String field.</exception>
    public static string LookupSPIName(Type service)
    {
        FieldInfo field = service.GetField("NAME");
        if (field is null)
            throw new NoSuchFieldException("NAME");
        if (field.IsStatic && (field.IsInitOnly || field.IsLiteral) && Objects.Equals(field.DeclaringType, service) && Objects.Equals(field.FieldType, typeof(string)))
        {
            return (string)field.GetValue(null);
        }

        throw new InvalidOperationException("No SPI name defined.");
    }

    /// <summary>
    /// Creates a new instance of the given <see cref="AbstractAnalysisFactory"/> by invoking the
    /// constructor, passing the given argument map.
    /// </summary>
    public static T NewFactoryClassInstance<T>(Type clazz, Dictionary<string, string> args)
    {
        try
        {
            return clazz.GetConstructor<T>(typeof(Dictionary<string, string>)).NewInstance<T>(args);
        }
        catch (TargetInvocationException ite)
        {
            Exception cause = ite.GetCause();
            if (cause is Exception)
            {
                throw (Exception)cause;
            }

            if (cause is Exception)
            {
                throw (Exception)cause;
            }

            throw new Exception("Unexpected checked exception while calling constructor of " + clazz.GetName(), cause);
        }
        catch (ReflectiveOperationException e)
        {
            throw new NotSupportedException("Factory " + clazz.GetName() + " cannot be instantiated. This is likely due to missing Map<String,String> constructor.", e);
        }
    }
}

/// <summary>
/// Helper class for loading named SPIs from classpath (e.g. Tokenizers, TokenStreams).
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class AnalysisSPILoader
{
    /// <summary>
    /// Creates a new instance of the given <see cref="AbstractAnalysisFactory"/> by invoking the
    /// constructor, passing the given argument map.
    /// </summary>
    public static T NewFactoryClassInstance<T>(Type clazz, Dictionary<string, string> args)
    {
        return AnalysisSPILoader<T>.NewFactoryClassInstance<T>(clazz, args);
    }
}
