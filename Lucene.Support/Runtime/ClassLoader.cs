using System.Reflection;
using System.Runtime.Loader;

namespace Lucene.Support;

public class ClassLoader
{
    private Assembly assembly;

    public ClassLoader(Assembly assembly)
    {
        this.assembly = assembly;
    }

    public ClassLoader Parent
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    // Java looks through the whole class path: here the assembly itself, those loaded beside it, and the default context.
    public Stream? GetResourceAsStream(string resource)
    {
        return new[] { assembly }
            .Concat(AssemblyLoadContext.GetLoadContext(assembly)!.Assemblies)
            .Concat(AssemblyLoadContext.Default.Assemblies)
            .Where(candidate => !candidate.IsDynamic)
            .Select(candidate => TypeUtils.FindResourceStream(null, candidate, resource))
            .FirstOrDefault(stream => stream is not null);
    }

    internal Type Load(string name, bool v2)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var type = assembly.GetType(name);
            if (type is not null)
                return type;
        }
        return null;
    }
}
