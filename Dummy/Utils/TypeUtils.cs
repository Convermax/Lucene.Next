using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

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
        return Attribute.IsDefined(field, typeof(CompilerGeneratedAttribute));
    }
    public static bool IsAnnotationPresent(this FieldInfo field, Type type)
    {
        return field.GetCustomAttribute(type) is not null;
    }
    public static string GetCanonicalName(this Type type)
    {
        if (type.IsArray)
            return type.GetElementType()!.GetCanonicalName() + "[]";
        var name = (type.IsGenericType ? type.GetGenericTypeDefinition() : type).FullName!.Replace('+', '.');
        return System.Text.RegularExpressions.Regex.Replace(name, "`\\d+", "");
    }
    public static FieldInfo[] GetDeclaredFields(this Type type)
    {
        return type.GetFields();
    }
    public static bool DesiredAssertionStatus(this Type type)
    {
        return false;
    }
    public static string GetImplementationVersion(this Assembly type)
    {
        return type.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
    }
    public static T NewInstance<T>(this ConstructorInfo ctor, params object[] args)
    {
        return (T)ctor.Invoke(args);
    }
    public static Type AsSubclass(this Type type, Type other)
    {
        return type;
    }
    public static MethodInfo GetMethod(this Type type, string name,params Type[] argtypes)
    {
        return type.GetMethod(name, argtypes);
    }
    public static ConstructorInfo GetConstructor(this Type type,params Type[] argtypes)
    {
        var method =  type.GetConstructor(argtypes);
        if (method is null)
            throw new NoSuchMethodException();
        return method;
    }
    public static Type GetComponentType(this Type type)
    {
        return type.GetElementType();
    }
    public static Stream GetResourceAsStream(this Type type, string res)
    {
        return type.Assembly.GetManifestResourceStream(res);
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
        return type.Name.StartsWith("Anonymous", StringComparison.Ordinal);
    }
    public static bool IsAnnotationPresent(this Type type, Type another)
    {
        return type.GetCustomAttribute(another) is not null;
    }
    public static bool IsInstance(this Type type, object another)
    {
        return type.IsInstanceOfType(another);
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
    public static ConstructorInfo GetConstructor<T>(this Type type, Type arg)
    {
        return type.GetConstructor(new Type[] { arg });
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
