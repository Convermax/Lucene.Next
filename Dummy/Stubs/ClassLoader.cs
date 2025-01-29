

using System.Reflection;

namespace System;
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

    public Stream GetResourceAsStream(string resource)
    {
        throw new NotImplementedException();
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