using System.Reflection;

namespace Lucene.Support;

public class ServiceLoader
{
    public static IEnumerable<Type> Load(Type clazz, Assembly assembly)
    {
        foreach (var candidate in GetCandidates(clazz))
        {
            foreach (var type in GetTypes(candidate).Where(t => t.IsSubclassOf(clazz)))
            {
                if (type.IsNested || type.IsAbstract || type.IsGenericTypeDefinition)
                    continue;
                yield return type;
            }
        }
    }

    public static IEnumerable<T> Load<T>(Type clazz, Assembly assembly)
    {
        foreach (var candidate in GetCandidates(clazz))
        {
            foreach (var type in GetTypes(candidate).Where(t => t.IsSubclassOf(clazz)))
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition || type.IsNestedPrivate)
                    continue;
                if (!type.GetConstructors().Any(c => c.GetParameters().Length == 0))
                    continue;
                yield return (T)Activator.CreateInstance(type);
            }
        }
    }

    // An assembly may hold classes that need something which this application does not have. They stay out
    private static IEnumerable<Type> GetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            return e.Types.OfType<Type>();
        }
    }

    // A class derived from this one can only be where its assembly is referred to, be it through another one. An application has hundreds of others:
    // to load all their types takes a second, and fails where one of them lacks something that it refers to
    private static List<Assembly> GetCandidates(Type clazz)
    {
        string? folder = Path.GetDirectoryName(clazz.Assembly.Location);
        List<Assembly> loaded = [.. AppDomain.CurrentDomain.GetAssemblies().Where(a => Path.GetDirectoryName(a.Location) == folder)];
        var references = loaded.Select(a => a.GetReferencedAssemblies().Select(r => r.Name).ToHashSet()).ToList();
        var known = new HashSet<string?> { clazz.Assembly.GetName().Name };
        while (true)
        {
            int before = known.Count;
            for (int i = 0; i < loaded.Count; i++)
            {
                if (references[i].Overlaps(known))
                    known.Add(loaded[i].GetName().Name);
            }

            if (known.Count == before)
                return [.. loaded.Where(a => known.Contains(a.GetName().Name))];
        }
    }
}
