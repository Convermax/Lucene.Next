

using System.Reflection;

namespace J2N;
public class ClassLoader
{
    private Assembly assembly;

    public ClassLoader(Assembly assembly)
    {
        this.assembly = assembly;
    }

    public ClassLoader GetParent()
    {
        throw new NotImplementedException();
    }

    public Stream? GetResourceAsStream(string resource)
    {
        return TypeUtils.FindResourceStream(null, assembly, resource, searchLoadedLuceneAssemblies: true);
    }

    internal Type Load(string name, bool v2)
    {
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var type = assembly.GetType(name);
            if (type is not null)
                return type;
        }
        return null;
    }
}