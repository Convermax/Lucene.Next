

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
        return assembly.GetType(name);
    }
}