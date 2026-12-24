using System.Reflection;

namespace Lucene.Support;

public class Modifier
{
    public static bool IsFinal(FieldInfo field)
    {
        return field.IsInitOnly;
    }

    public static bool IsStatic(MemberInfo member)
    {
        return member switch
        {
            FieldInfo f => f.IsStatic,
            MethodBase m => m.IsStatic,
            PropertyInfo p => p.GetAccessors(true).Any(a => a.IsStatic),
            _ => false,
        };
    }

    public static bool IsStatic(int modifiers) => (modifiers & 0x0008) != 0;
}
