using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class ServiceLoader
{
    public static IEnumerable<Type> Load(Type clazz, ClassLoader classloader)
    {
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (Path.GetDirectoryName(assembly.Location) != Path.GetDirectoryName(clazz.Assembly.Location))
                continue;

            if (assembly.FullName.StartsWith("Microsoft.", StringComparison.Ordinal))
                continue;
            foreach (var type in assembly.GetTypes().Where(t => t.IsSubclassOf(clazz)))
            {
                if (type.IsNested || type.IsAbstract || type.IsGenericTypeDefinition)
                    continue;
                yield return type;
            }
        }
    }
    public static IEnumerable<T> Load<T>(Type clazz, ClassLoader classloader)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (Path.GetDirectoryName(assembly.Location) != Path.GetDirectoryName(clazz.Assembly.Location))
                continue;
            if (assembly.FullName.StartsWith("Microsoft.", StringComparison.Ordinal))
                continue;
            foreach (var type in assembly.GetTypes().Where(t => t.IsSubclassOf(clazz)))
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition || type.IsNestedPrivate)
                    continue;
                if(!type.GetConstructors().Any(c=>c.GetParameters().Length == 0))
                    continue;
                yield return (T)Activator.CreateInstance(type);
            }
        }
    }

}
