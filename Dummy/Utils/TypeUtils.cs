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
    public static string GetName(this FieldInfo field)
    {
        return field.Name;
    }
    public static bool IsSynthetic(this MethodInfo field)
    {
        throw new NotImplementedException();
    }
    public static bool IsAnnotationPresent(this FieldInfo field, Type type)
    {
        throw new NotImplementedException();
    }
    public static string GetCanonicalName(this Type type)
    {
        throw new NotImplementedException();
    }
    public static FieldInfo[] GetDeclaredFields(this Type type)
    {
        return type.GetFields();
    }
    public static bool DesiredAssertionStatus(this Type type)
    {
        throw new NotImplementedException();
    }
    public static string GetImplementationVersion(this Assembly type)
    {
        throw new NotImplementedException();
    }
    public static T NewInstance<T>(this ConstructorInfo ctor, params object[] args)
    {
        throw new NotImplementedException();
    }
    public static Type AsSubclass(this Type type, Type other)
    {
        return type;
    }
    public static MethodInfo GetMethod(this Type type, string name,params Type[] argtypes)
    {
        throw new NotImplementedException();
    }
    public static ConstructorInfo GetConstructor(this Type type,params Type[] argtypes)
    {
        throw new NotImplementedException();
    }
    public static Type GetComponentType(this Type type)
    {
        throw new NotImplementedException();
    }
    public static Stream GetResourceAsStream(this Type type, string res)
    {
        throw new NotImplementedException();
    }
    public static Type GetSuperclass(this Type type)
    {
        return type.BaseType;
    }
    public static Module GetModule(this Type type)
    {
        throw new NotImplementedException();
    }
    public static bool IsAnonymousClass(this Type type)
    {
        throw new NotImplementedException();
    }
    public static bool IsAnnotationPresent(this Type type, Type another)
    {
        return type.GetCustomAttribute(another) is not null;
    }
    public static bool IsInstance(this Type type, object another)
    {
        return type.IsInstanceOfType(another);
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
        return (T)obj;
    }

    public static ClassLoader GetClassLoader(this Type type)
    {
        return new ClassLoader(type.Assembly);

    }
    public static Constructor<T> GetConstructor<T>(this Type type, Type arg)
    {
        throw new NotImplementedException();
    }
    public static T? GetAnnotation<T>(this Type type, Type arg)
        where T: Attribute
    {
        return type.GetCustomAttribute<T>();
    }
    public static Uri GetResource(this Type type ,string name)
    {
        throw new NotImplementedException();

    }
    
}
