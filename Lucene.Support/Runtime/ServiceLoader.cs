using System.Reflection;

namespace Lucene.Support;

public class ServiceLoader
{
    public static IEnumerable<Type> Load(Type clazz, Assembly assembly)
    {
        foreach (var candidate in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (Path.GetDirectoryName(candidate.Location) != Path.GetDirectoryName(clazz.Assembly.Location))
                continue;

            if (candidate.FullName?.StartsWith("Microsoft.", StringComparison.Ordinal) == true)
                continue;
            foreach (var type in candidate.GetTypes().Where(t => t.IsSubclassOf(clazz)))
            {
                if (type.IsNested || type.IsAbstract || type.IsGenericTypeDefinition)
                    continue;
                yield return type;
            }
        }
    }

    public static IEnumerable<T> Load<T>(Type clazz, Assembly assembly)
    {
        foreach (var candidate in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (Path.GetDirectoryName(candidate.Location) != Path.GetDirectoryName(clazz.Assembly.Location))
                continue;
            if (candidate.FullName?.StartsWith("Microsoft.", StringComparison.Ordinal) == true)
                continue;
            foreach (var type in candidate.GetTypes().Where(t => t.IsSubclassOf(clazz)))
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition || type.IsNestedPrivate)
                    continue;
                if (!type.GetConstructors().Any(c => c.GetParameters().Length == 0))
                    continue;
                yield return (T)Activator.CreateInstance(type);
            }
        }
    }
}
