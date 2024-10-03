using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class TypeUtils
{
    public static string GetName(this Type type)
    {
        return type.FullName;
    }
    public static string GetCanonicalName(this Type type)
    {
        throw new NotImplementedException();
    }
    public static Type GetSuperclass(this Type type)
    {
        return type.BaseType;
    }
    public static bool IsAnonymousClass(this Type type)
    {
        throw new NotImplementedException();
    }
    public static bool IsInstance(this Type type, object another)
    {
        throw new NotImplementedException();
    }
    public static string GetName(this Assembly assembly)
    {
        return assembly.FullName;
    }
    public static Assembly GetPackage(this Type type)
    {
        return type.Assembly;
    }
    public static string GetSimpleName(this Type type)
    {
        return type.Name;
    }

    public static T Cast<T>(this Type type, object obj)
    {
        throw new NotImplementedException();
    }

    public static ClassLoader GetClassLoader(this Type type)
    {
        throw new NotImplementedException();

    }
    public static Constructor<T> GetConstructor<T>(this Type type, Type arg)
    {
        throw new NotImplementedException();
    }
}
